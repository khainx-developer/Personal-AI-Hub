# Shared helpers for backup.ps1, restore-check.ps1 and the tests.
# Compatible with Windows PowerShell 5.1. Keep this file ASCII-only.

function Get-RepoRoot {
    return [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
}

function Get-ComposeFile {
    return Join-Path (Get-RepoRoot) 'deploy\compose\core.compose.yml'
}

function Get-DefaultBackupRoot {
    return Join-Path $env:USERPROFILE 'PersonalAIHub-backups'
}

# The only logging path. Redacts the database password if it is set.
function Write-SafeLog {
    param([string]$Message)
    $secret = $env:POSTGRES_PASSWORD
    if ($secret) { $Message = $Message.Replace($secret, '***') }
    Write-Host $Message
}

function Assert-OutsideRepo {
    param([string]$Path, [string]$RepoRoot)
    $sep = [string][System.IO.Path]::DirectorySeparatorChar
    $full = [System.IO.Path]::GetFullPath($Path).TrimEnd('\', '/')
    $repo = [System.IO.Path]::GetFullPath($RepoRoot).TrimEnd('\', '/')
    if ($full.Equals($repo, [System.StringComparison]::OrdinalIgnoreCase) -or
        $full.StartsWith($repo + $sep, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Backup path '$full' is inside the repository '$repo'. Choose a folder outside the repo."
    }
}

$script:SetNameFormat = 'yyyyMMdd-HHmmss'

function ConvertTo-SetDate {
    param([string]$Name)
    $parsed = [datetime]::MinValue
    $ok = [datetime]::TryParseExact($Name, $script:SetNameFormat,
        [System.Globalization.CultureInfo]::InvariantCulture,
        [System.Globalization.DateTimeStyles]::None, [ref]$parsed)
    if ($ok) { return $parsed }
    return $null
}

# ISO 8601 week key. [System.Globalization.ISOWeek] does not exist on .NET Framework.
function Get-IsoWeekKey {
    param([datetime]$Date)
    $thursday = $Date.Date.AddDays(3 - (([int]$Date.DayOfWeek + 6) % 7))
    $week = [int][math]::Floor(($thursday.DayOfYear - 1) / 7) + 1
    return ('{0}-W{1:00}' -f $thursday.Year, $week)
}

# Newest $Daily sets are kept, then the newest set of each of the next $Weekly distinct ISO weeks.
function Select-BackupSetsToKeep {
    param([string[]]$SetNames, [int]$Daily = 7, [int]$Weekly = 4)
    $sorted = @($SetNames | Where-Object { $null -ne (ConvertTo-SetDate $_) } | Sort-Object -Descending)
    $keep = New-Object System.Collections.Generic.List[string]
    $weeks = New-Object System.Collections.Generic.HashSet[string]
    for ($i = 0; $i -lt $sorted.Count; $i++) {
        if ($i -lt $Daily) { $keep.Add($sorted[$i]); continue }
        if ($weeks.Count -ge $Weekly) { break }
        $key = Get-IsoWeekKey (ConvertTo-SetDate $sorted[$i])
        if ($weeks.Add($key)) { $keep.Add($sorted[$i]) }
    }
    return $keep.ToArray()
}

# Folders whose names are not set timestamps, and sets dated after $Now (clock skew), are never touched.
function Invoke-Retention {
    param([string]$BackupRoot, [datetime]$Now = (Get-Date))
    if (-not (Test-Path -LiteralPath $BackupRoot)) { return @() }
    $names = @(Get-ChildItem -LiteralPath $BackupRoot -Directory |
        Where-Object { $d = ConvertTo-SetDate $_.Name; $null -ne $d -and $d -le $Now } |
        ForEach-Object { $_.Name })
    $keep = @(Select-BackupSetsToKeep $names)
    $removed = @()
    foreach ($name in $names) {
        if ($keep -notcontains $name) {
            Remove-Item -LiteralPath (Join-Path $BackupRoot $name) -Recurse -Force
            $removed += $name
        }
    }
    return $removed
}

function Get-FileManifest {
    param([string]$Directory)
    $root = [System.IO.Path]::GetFullPath($Directory).TrimEnd('\', '/')
    $hashes = [ordered]@{}
    $files = @(Get-ChildItem -LiteralPath $root -Recurse -File -Force | Sort-Object FullName)
    foreach ($f in $files) {
        $rel = $f.FullName.Substring($root.Length + 1).Replace('\', '/')
        $hashes[$rel] = (Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    }
    return [pscustomobject]@{ count = $files.Count; sha256 = $hashes }
}

# Returns a list of human-readable differences; empty means the manifests match.
function Compare-FileManifest {
    param($Expected, $Actual)
    $diffs = @()
    if ([int]$Expected.count -ne [int]$Actual.count) {
        $diffs += "file count: expected $($Expected.count), got $($Actual.count)"
    }
    $exp = @{}
    foreach ($p in $Expected.sha256.PSObject.Properties) { $exp[$p.Name] = $p.Value }
    $act = @{}
    foreach ($p in $Actual.sha256.PSObject.Properties) { $act[$p.Name] = $p.Value }
    foreach ($k in $exp.Keys) {
        if (-not $act.ContainsKey($k)) { $diffs += "missing file: $k" }
        elseif ($act[$k] -ne $exp[$k]) { $diffs += "checksum differs: $k" }
    }
    foreach ($k in $act.Keys) {
        if (-not $exp.ContainsKey($k)) { $diffs += "unexpected file: $k" }
    }
    return $diffs
}

function Get-TarExe {
    # Git Bash's GNU tar reads "C:" as a remote host, so prefer the Windows built-in bsdtar.
    $builtin = Join-Path $env:SystemRoot 'System32\tar.exe'
    if ($env:SystemRoot -and (Test-Path -LiteralPath $builtin)) { return $builtin }
    return 'tar'
}

function Invoke-Native {
    param([string]$File, [string[]]$Arguments = @(), [string]$InputText, [switch]$Throw)
    $old = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        if ($PSBoundParameters.ContainsKey('InputText')) { $raw = $InputText | & $File @Arguments 2>&1 }
        else { $raw = & $File @Arguments 2>&1 }
        $code = $LASTEXITCODE
    }
    finally { $ErrorActionPreference = $old }
    $out = @(); $err = @()
    foreach ($item in @($raw)) {
        if ($item -is [System.Management.Automation.ErrorRecord]) { $err += $item.ToString() }
        elseif ($null -ne $item) { $out += [string]$item }
    }
    if ($Throw -and $code -ne 0) {
        $detail = (($err + $out) -join ' ').Trim()
        $label = Split-Path -Leaf $File
        if ($Arguments.Count -gt 0) { $label = "$label $($Arguments[0])" }
        $msg = "$label failed (exit $code): $detail"
        $secret = $env:POSTGRES_PASSWORD
        if ($secret) { $msg = $msg.Replace($secret, '***') }
        throw $msg
    }
    return [pscustomobject]@{ ExitCode = $code; Stdout = $out; Stderr = $err }
}

function New-DocumentsArchive {
    param([string]$Directory, [string]$ArchivePath)
    Invoke-Native (Get-TarExe) @('-czf', $ArchivePath, '-C', $Directory, '.') -Throw | Out-Null
}

function Expand-DocumentsArchive {
    param([string]$ArchivePath, [string]$Destination)
    New-Item -ItemType Directory -Path $Destination -Force | Out-Null
    Invoke-Native (Get-TarExe) @('-xzf', $ArchivePath, '-C', $Destination) -Throw | Out-Null
}

# Image tags as pinned in the compose file: { postgres = '...'; qdrant = '...'; ollama = '...' }.
function Get-ComposeImages {
    param([string]$ComposeFile = (Get-ComposeFile))
    $images = [ordered]@{}
    $service = $null
    foreach ($line in Get-Content -LiteralPath $ComposeFile) {
        if ($line -match '^  (\w+):\s*$') { $service = $Matches[1] }
        elseif ($line -match '^    image:\s*(\S+)' -and $service) { $images[$service] = $Matches[1] }
    }
    return $images
}

function Get-PinnedModels {
    param([string]$Path = (Join-Path $PSScriptRoot 'models.txt'))
    return @(Get-Content -LiteralPath $Path |
        ForEach-Object { $_.Trim() } |
        Where-Object { $_ -and -not $_.StartsWith('#') })
}

# Row counts for every user table, as one JSON object { "schema.table": count }.
$script:RowCountSql = @'
SELECT coalesce(json_object_agg(t.name, t.cnt ORDER BY t.name), '{}'::json)
FROM (
  SELECT table_schema || '.' || table_name AS name,
         (xpath('/row/c/text()', query_to_xml(format('SELECT count(*) AS c FROM %I.%I', table_schema, table_name), false, true, '')))[1]::text::bigint AS cnt
  FROM information_schema.tables
  WHERE table_type = 'BASE TABLE' AND table_schema NOT IN ('pg_catalog', 'information_schema')
) t;
'@

function Get-RowCountSql { return $script:RowCountSql }

# The trailing '#' comments out the CR that PowerShell appends to piped input.
# HTTP request to Qdrant over bash /dev/tcp inside a container (the image has no curl or wget).
# $DockerPrefix is the docker arguments up to and including the container, for example
# @('exec','-i','name') or @('compose','-f',$file,'exec','-T','qdrant').
function Invoke-QdrantHttp {
    param([string[]]$DockerPrefix, [string]$Method, [string]$Path, [string]$Body = '')
    $length = [System.Text.Encoding]::ASCII.GetByteCount($Body)
    $request = "$Method $Path HTTP/1.0\r\nHost: localhost\r\nContent-Type: application/json\r\nContent-Length: $length\r\n\r\n$Body"
    $bashScript = "exec 3<>/dev/tcp/127.0.0.1/6333`nprintf '$request' >&3`ncat <&3 #"
    $res = Invoke-Native 'docker' ($DockerPrefix + @('bash', '-s')) -InputText $bashScript
    $lines = @($res.Stdout | ForEach-Object { $_.TrimEnd("`r") })
    if ($res.ExitCode -ne 0 -or $lines.Count -eq 0) { throw "Qdrant request $Method $Path failed: $($res.Stderr -join ' ')" }
    $status = 0
    if ($lines[0] -match ' (\d{3}) ') { $status = [int]$Matches[1] }
    $blank = [array]::IndexOf($lines, '')
    $bodyText = ''
    if ($blank -ge 0 -and $blank + 1 -lt $lines.Count) { $bodyText = ($lines[($blank + 1)..($lines.Count - 1)]) -join "`n" }
    if ($status -lt 200 -or $status -ge 300) { throw "Qdrant $Method $Path returned HTTP ${status}: $bodyText" }
    return $bodyText
}

function Get-QdrantCollections {
    param([string[]]$DockerPrefix)
    $r = Invoke-QdrantHttp $DockerPrefix 'GET' '/collections' | ConvertFrom-Json
    return @($r.result.collections | ForEach-Object { $_.name })
}

function Get-QdrantPointCount {
    param([string[]]$DockerPrefix, [string]$Collection)
    $r = Invoke-QdrantHttp $DockerPrefix 'POST' "/collections/$Collection/points/count" '{"exact":true}' | ConvertFrom-Json
    return [long]$r.result.count
}
