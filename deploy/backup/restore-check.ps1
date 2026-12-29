# Restores a backup set into scratch containers and checks it. Never touches the live stack or its volumes.
# Prints PASS/FAIL/SKIPPED per condition. Exit 0 only if no condition FAILED.
param(
    [string]$BackupSet,
    [string]$BackupRoot = (Join-Path $env:USERPROFILE 'PersonalAIHub-backups'),
    [switch]$SkipQdrant
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib.ps1')

$results = New-Object System.Collections.Generic.List[object]
function Add-Result([string]$Name, [string]$Status, [string]$Detail = '') {
    $results.Add([pscustomobject]@{ Name = $Name; Status = $Status; Detail = $Detail })
    $line = '{0,-8} {1}' -f $Status, $Name
    if ($Detail) { $line += ": $Detail" }
    Write-SafeLog $line
}

$suffix = [guid]::NewGuid().ToString('N').Substring(0, 8)
$network = "pah-restorecheck-$suffix"
$pgName = "pah-restorecheck-pg-$suffix"
$qdName = "pah-restorecheck-qd-$suffix"
$tempDir = Join-Path ([System.IO.Path]::GetTempPath()) "pah-restorecheck-$suffix"

try {
    if (-not $BackupSet) {
        $newest = Get-ChildItem -LiteralPath $BackupRoot -Directory -ErrorAction SilentlyContinue |
            Where-Object { $null -ne (ConvertTo-SetDate $_.Name) } | Sort-Object Name -Descending | Select-Object -First 1
        if (-not $newest) { throw "No backup set found under '$BackupRoot'." }
        $BackupSet = $newest.FullName
    }
    if (-not (Test-Path -LiteralPath $BackupSet -PathType Container)) { throw "Backup set '$BackupSet' does not exist." }
    $manifest = Get-Content -LiteralPath (Join-Path $BackupSet 'manifest.json') -Raw | ConvertFrom-Json
    Write-SafeLog "Checking backup set: $BackupSet"

    New-Item -ItemType Directory -Path $tempDir | Out-Null
    Invoke-Native 'docker' @('network', 'create', '--internal', $network) -Throw | Out-Null

    # Postgres: scratch container from the pinned image, no volume, no published port, no password.
    $pgOk = $false
    try {
        Invoke-Native 'docker' @('run', '-d', '--name', $pgName, '--network', $network,
            '-e', 'POSTGRES_HOST_AUTH_METHOD=trust', '-e', 'POSTGRES_DB=restorecheck', $manifest.images.postgres) -Throw | Out-Null
        $ready = $false
        for ($i = 0; $i -lt 60 -and -not $ready; $i++) {
            # TCP probe: the init-time server listens on the socket only, so this waits for the final server.
            $ready = (Invoke-Native 'docker' @('exec', $pgName, 'pg_isready', '-h', '127.0.0.1', '-U', 'postgres')).ExitCode -eq 0
            if (-not $ready) { Start-Sleep -Seconds 1 }
        }
        if (-not $ready) { throw 'Scratch PostgreSQL did not become ready.' }
        Invoke-Native 'docker' @('cp', (Join-Path $BackupSet 'postgres.dump'), "${pgName}:/tmp/postgres.dump") -Throw | Out-Null
        Invoke-Native 'docker' @('exec', $pgName, 'pg_restore', '-U', 'postgres', '-d', 'restorecheck', '--no-owner', '--no-privileges', '/tmp/postgres.dump') -Throw | Out-Null
        $pgOk = $true
    }
    catch {
        $why = "restore failed: $($_.Exception.Message)"
        Add-Result 'postgres-rowcounts' 'FAIL' $why
        Add-Result 'postgres-testrecord' 'FAIL' $why
    }

    if ($pgOk) {
        $psql = @('exec', '-i', $pgName, 'psql', '-v', 'ON_ERROR_STOP=1', '-U', 'postgres', '-d', 'restorecheck', '-At', '-f', '-')
        $expected = Get-Content -LiteralPath (Join-Path $BackupSet 'rowcounts.json') -Raw | ConvertFrom-Json
        $actualJson = (Invoke-Native 'docker' $psql -InputText (Get-RowCountSql) -Throw).Stdout -join ''
        $actual = $actualJson | ConvertFrom-Json
        $exp = @{}; foreach ($p in $expected.PSObject.Properties) { $exp[$p.Name] = [long]$p.Value }
        $act = @{}; foreach ($p in $actual.PSObject.Properties) { $act[$p.Name] = [long]$p.Value }
        $diffs = @()
        foreach ($k in $exp.Keys) {
            if (-not $act.ContainsKey($k)) { $diffs += "$k missing after restore" }
            elseif ($act[$k] -ne $exp[$k]) { $diffs += "$k expected $($exp[$k]), got $($act[$k])" }
        }
        foreach ($k in $act.Keys) { if (-not $exp.ContainsKey($k)) { $diffs += "$k not in backup counts" } }
        if ($diffs.Count -eq 0) { Add-Result 'postgres-rowcounts' 'PASS' "$($exp.Count) table(s)" }
        else { Add-Result 'postgres-rowcounts' 'FAIL' ($diffs -join '; ') }

        $table = $manifest.testRecord.table
        $key = $manifest.testRecord.key
        if ($table -notmatch '^[A-Za-z_][A-Za-z0-9_]*$' -or $key -notmatch '^[A-Za-z0-9_-]+$') {
            Add-Result 'postgres-testrecord' 'FAIL' 'manifest test record has an unsafe name or key'
        }
        else {
            $found = (Invoke-Native 'docker' $psql -InputText "SELECT count(*) FROM $table WHERE key = '$key';" -Throw).Stdout -join ''
            if ($found.Trim() -eq '1') { Add-Result 'postgres-testrecord' 'PASS' "$table/$key found" }
            else { Add-Result 'postgres-testrecord' 'FAIL' "$table/$key not found in restored database" }
        }
    }

    # Qdrant: optional. Skipped when the set has no snapshots or -SkipQdrant is given.
    if ($SkipQdrant) { Add-Result 'qdrant-pointcount' 'SKIPPED' '-SkipQdrant given' }
    elseif ($null -eq $manifest.qdrant) { Add-Result 'qdrant-pointcount' 'SKIPPED' 'backup set has no Qdrant snapshot' }
    else {
        try {
            Invoke-Native 'docker' @('run', '-d', '--name', $qdName, '--network', $network, $manifest.images.qdrant) -Throw | Out-Null
            $qd = @('exec', '-i', $qdName)
            $ready = $false
            for ($i = 0; $i -lt 60 -and -not $ready; $i++) {
                try { Invoke-QdrantHttp $qd 'GET' '/readyz' | Out-Null; $ready = $true } catch { Start-Sleep -Seconds 1 }
            }
            if (-not $ready) { throw 'Scratch Qdrant did not become ready.' }
            $diffs = @()
            foreach ($p in $manifest.qdrant.PSObject.Properties) {
                $c = $p.Name
                $snapFile = Join-Path $BackupSet "qdrant\$c.snapshot"
                Invoke-Native 'docker' @('cp', $snapFile, "${qdName}:/qdrant/snapshots/restore.snapshot") -Throw | Out-Null
                Invoke-QdrantHttp $qd 'PUT' "/collections/$c/snapshots/recover" '{"location":"file:///qdrant/snapshots/restore.snapshot"}' | Out-Null
                if ((Get-QdrantCollections $qd) -notcontains $c) { $diffs += "$c collection missing after recover"; continue }
                $n = Get-QdrantPointCount $qd $c
                if ($n -ne [long]$p.Value) { $diffs += "$c expected $($p.Value) points, got $n" }
            }
            if ($diffs.Count -eq 0) { Add-Result 'qdrant-pointcount' 'PASS' "$(@($manifest.qdrant.PSObject.Properties).Count) collection(s)" }
            else { Add-Result 'qdrant-pointcount' 'FAIL' ($diffs -join '; ') }
        }
        catch { Add-Result 'qdrant-pointcount' 'FAIL' "restore failed: $($_.Exception.Message)" }
    }

    # Document files: extract into a scratch directory and compare count and checksums.
    try {
        $extract = Join-Path $tempDir 'documents'
        Expand-DocumentsArchive (Join-Path $BackupSet 'documents.tar.gz') $extract
        $expectedFiles = Get-Content -LiteralPath (Join-Path $BackupSet 'files.json') -Raw | ConvertFrom-Json
        $diffs = @(Compare-FileManifest $expectedFiles (Get-FileManifest $extract | ConvertTo-Json -Depth 5 | ConvertFrom-Json))
        if ($diffs.Count -eq 0) { Add-Result 'files-count-checksums' 'PASS' "$($expectedFiles.count) file(s)" }
        else { Add-Result 'files-count-checksums' 'FAIL' ($diffs -join '; ') }
    }
    catch { Add-Result 'files-count-checksums' 'FAIL' $_.Exception.Message }
}
catch {
    Add-Result 'restore-check' 'FAIL' $_.Exception.Message
}
finally {
    foreach ($name in @($pgName, $qdName)) { Invoke-Native 'docker' @('rm', '-f', '-v', $name) | Out-Null }
    Invoke-Native 'docker' @('network', 'rm', $network) | Out-Null
    if (Test-Path -LiteralPath $tempDir) { Remove-Item -LiteralPath $tempDir -Recurse -Force -ErrorAction SilentlyContinue }
}

$failed = @($results | Where-Object { $_.Status -eq 'FAIL' })
if ($failed.Count -gt 0) {
    Write-SafeLog "Restore check FAILED: $(($failed | ForEach-Object { $_.Name }) -join ', ')"
    exit 1
}
Write-SafeLog 'Restore check passed'
exit 0
