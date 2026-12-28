<#
.SYNOPSIS
Builds the EF Core migration bundle for AppDbContext. Never connects to a database.

.DESCRIPTION
Writes artifacts/migrations/efbundle.exe. Running the bundle is a separate, manual deploy step:
see docs/runbooks/model-router-migration.md.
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

    # The Worker is the startup host; the DbContext and migrations live in Infrastructure.
    dotnet tool run dotnet-ef migrations bundle `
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
