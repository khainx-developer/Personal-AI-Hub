# Backs up PostgreSQL (pg_dump), the original document files (tar.gz) and, optionally, Qdrant snapshots.
# Output goes only to a folder outside the repo. Exit 0 = ok, non-zero = failure. Prints the set path on success.
param(
    [string]$BackupRoot = (Join-Path $env:USERPROFILE 'PersonalAIHub-backups'),
    [string]$DocumentsDir = $env:DOCUMENTS_DIR,
    [switch]$IncludeQdrant
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib.ps1')

$setPath = $null
try {
    $repoRoot = Get-RepoRoot
    $BackupRoot = [System.IO.Path]::GetFullPath($BackupRoot)
    Assert-OutsideRepo $BackupRoot $repoRoot

    if (-not $DocumentsDir) { $DocumentsDir = Join-Path $env:USERPROFILE 'PersonalAIHub-data\documents' }
    if (-not (Test-Path -LiteralPath $DocumentsDir -PathType Container)) {
        throw "DOCUMENTS_DIR '$DocumentsDir' does not exist. Create it or set DOCUMENTS_DIR."
    }

    $composeFile = Get-ComposeFile
    $pg = @('compose', '-f', $composeFile, 'exec', '-T', 'postgres')
    $qd = @('compose', '-f', $composeFile, 'exec', '-T', 'qdrant')
    $psql = 'psql -v ON_ERROR_STOP=1 -U $POSTGRES_USER -d $POSTGRES_DB -At -f -'

    $setName = (Get-Date).ToString($script:SetNameFormat)
    $setPath = Join-Path $BackupRoot $setName
    New-Item -ItemType Directory -Path $setPath -Force | Out-Null
    Write-SafeLog "Backup set: $setPath"

    # A fixed canary row that the restore check must find again. It is the only data the scripts write.
    $probeSql = @"
CREATE TABLE IF NOT EXISTS backup_probe (key text PRIMARY KEY, set_name text NOT NULL, created_utc timestamptz NOT NULL DEFAULT now());
INSERT INTO backup_probe (key, set_name) VALUES ('probe-001', '$setName')
  ON CONFLICT (key) DO UPDATE SET set_name = EXCLUDED.set_name, created_utc = now();
"@
    Invoke-Native 'docker' ($pg + @('sh', '-c', $psql)) -InputText $probeSql -Throw | Out-Null

    # Counts are taken before and after the dump. A difference means writes happened during the backup.
    $countsBefore = (Invoke-Native 'docker' ($pg + @('sh', '-c', $psql)) -InputText (Get-RowCountSql) -Throw).Stdout -join ''
    Write-SafeLog 'Dumping PostgreSQL'
    $dumpCmd = 'pg_dump -Fc -U $POSTGRES_USER -d $POSTGRES_DB -f /tmp/postgres.dump'
    Invoke-Native 'docker' ($pg + @('sh', '-c', $dumpCmd)) -Throw | Out-Null
    $countsAfter = (Invoke-Native 'docker' ($pg + @('sh', '-c', $psql)) -InputText (Get-RowCountSql) -Throw).Stdout -join ''
    try {
        Invoke-Native 'docker' @('compose', '-f', $composeFile, 'cp', 'postgres:/tmp/postgres.dump', (Join-Path $setPath 'postgres.dump')) -Throw | Out-Null
    }
    finally {
        Invoke-Native 'docker' ($pg + @('rm', '-f', '/tmp/postgres.dump')) | Out-Null
    }
    if ($countsBefore -ne $countsAfter) {
        throw 'Row counts changed while the dump ran. Stop writers and run the backup again.'
    }
    Set-Content -LiteralPath (Join-Path $setPath 'rowcounts.json') -Value $countsAfter -Encoding Ascii

    Write-SafeLog 'Archiving document files'
    New-DocumentsArchive $DocumentsDir (Join-Path $setPath 'documents.tar.gz')
    $files = Get-FileManifest $DocumentsDir
    $files | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $setPath 'files.json') -Encoding Ascii

    $qdrantCounts = $null
    if ($IncludeQdrant) {
        Write-SafeLog 'Snapshotting Qdrant'
        $qdrantCounts = [ordered]@{}
        New-Item -ItemType Directory -Path (Join-Path $setPath 'qdrant') | Out-Null
        foreach ($c in (Get-QdrantCollections $qd)) {
            $qdrantCounts[$c] = Get-QdrantPointCount $qd $c
            $snap = (Invoke-QdrantHttp $qd 'POST' "/collections/$c/snapshots" | ConvertFrom-Json).result.name
            $dest = Join-Path $setPath "qdrant\$c.snapshot"
            try {
                Invoke-Native 'docker' @('compose', '-f', $composeFile, 'cp', "qdrant:/qdrant/snapshots/$c/$snap", $dest) -Throw | Out-Null
            }
            finally {
                # The copy lives in the backup set; do not leave a second one growing in the live container.
                Invoke-QdrantHttp $qd 'DELETE' "/collections/$c/snapshots/$snap" | Out-Null
            }
        }
    }

    $artifacts = [ordered]@{}
    foreach ($f in (Get-ChildItem -LiteralPath $setPath -Recurse -File | Sort-Object FullName)) {
        $rel = $f.FullName.Substring($setPath.Length + 1).Replace('\', '/')
        $artifacts[$rel] = (Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    }
    $manifest = [ordered]@{
        createdUtc  = (Get-Date).ToUniversalTime().ToString('o')
        images      = Get-ComposeImages $composeFile
        ollamaModels = @(Get-PinnedModels)
        artifacts   = $artifacts
        qdrant      = $qdrantCounts
        testRecord  = [ordered]@{ table = 'backup_probe'; key = 'probe-001' }
    }
    $manifest | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $setPath 'manifest.json') -Encoding Ascii

    $removed = @(Invoke-Retention $BackupRoot (Get-Date))
    if ($removed.Count -gt 0) { Write-SafeLog "Retention removed $($removed.Count) old set(s)" }
    Write-Output $setPath
    exit 0
}
catch {
    $msg = $_.Exception.Message
    $secret = $env:POSTGRES_PASSWORD
    if ($secret) { $msg = $msg.Replace($secret, '***') }
    Write-SafeLog "Backup failed: $msg"
    if ($setPath -and (Test-Path -LiteralPath $setPath)) { Remove-Item -LiteralPath $setPath -Recurse -Force -ErrorAction SilentlyContinue }
    exit 1
}
