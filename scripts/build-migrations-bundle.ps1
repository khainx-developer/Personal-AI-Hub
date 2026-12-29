<#
.SYNOPSIS
Builds the EF Core migration bundle for AppDbContext. Never connects to a database.

.DESCRIPTION
Writes artifacts/migrations/efbundle.exe. Optional and not part of the deploy: the migrator service
applies migrations on every deploy. See docs/runbooks/model-router-migration.md.
#>
[CmdletBinding()]
param(
    [string] $Output = 'artifacts/migrations/efbundle.exe'
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot
try {
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Output) | Out-Null

    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw 'dotnet tool restore failed' }

    # Call the restored tool directly from the NuGet tool store instead of `dotnet tool run`.
    $manifest = Get-Content -Raw 'dotnet-tools.json' | ConvertFrom-Json
    $version = $manifest.tools.'dotnet-ef'.version
    $packages = ((dotnet nuget locals global-packages -l) -replace '^global-packages:\s*', '').Trim()
    $efDll = Get-ChildItem (Join-Path $packages "dotnet-ef/$version/tools") -Recurse -Filter 'dotnet-ef.dll' |
        Sort-Object FullName -Descending | Select-Object -First 1
    if (-not $efDll) { throw "dotnet-ef $version not found in $packages after tool restore" }
    # The tool targets an older runtime than the installed SDK; let it roll forward.
    $env:DOTNET_ROLL_FORWARD = 'Major'

    # The Worker is the startup host; the DbContext and migrations live in Infrastructure.
    dotnet $efDll.FullName migrations bundle `
        --project src/PersonalAIHub.Infrastructure `
        --startup-project src/PersonalAIHub.Worker `
        --context AppDbContext `
        --output $Output `
        --force
    if ($LASTEXITCODE -ne 0) { throw 'dotnet ef migrations bundle failed' }

    Write-Host "Bundle written to $Output. It has NOT been run."
}
finally {
    Pop-Location
}
