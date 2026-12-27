# 0002. Package and SDK versions

Status: Accepted

## Context

Milestone 1 creates the solution skeleton. The SDK and test package versions must be fixed in one place so builds are reproducible and no project file carries its own version.

## Decision

- `global.json` pins .NET SDK `10.0.100` with `rollForward` set to `latestFeature`, so any 10.0.x SDK is accepted. The test runner is set to Microsoft.Testing.Platform in `global.json`, which the .NET 10 SDK requires for xunit v3 under `dotnet test`.
- Central package management is on (`ManagePackageVersionsCentrally`). Versions live only in `Directory.Packages.props`; `PackageReference` entries have no `Version`.
- Pinned stable versions:
  - `xunit.v3` 4.0.4
  - `Microsoft.Extensions.Hosting` 10.0.16 (Worker host; the Worker SDK does not bring it in)
  - `Microsoft.NET.Test.Sdk` 18.13.0
- Shared settings in `Directory.Build.props`: `net10.0`, nullable, implicit usings, warnings as errors, C# 14.

## Consequences

- Upgrading a package or the SDK line is a one-file change plus an update to this ADR.
- Every new package must be added to `Directory.Packages.props` first.
