---
name: dotnet-module
description: Add a new project or feature module to the PersonalAIHub solution with correct references, packages, and test project. Use when creating any new src/ project or a module under src/PersonalAIHub.Application or src/Modules.
---

# Add a .NET module

1. Check the dependency rules in AGENTS.md. Decide the allowed references before creating anything. Domain references nothing; Application references Domain only.
2. Create the project (net10.0, class library unless it is a host):
   `dotnet new classlib -n PersonalAIHub.<Name> -o src/Modules/<Name>` (or `src/PersonalAIHub.<Name>` for a shared layer)
3. Add it to the solution: `dotnet sln PersonalAIHub.slnx add <project path>`
4. Do NOT put versions in the csproj. Add `<PackageVersion>` entries to `Directory.Packages.props` and bare `<PackageReference Include="..." />` in the project.
5. Shared settings (TargetFramework, Nullable, ImplicitUsings, TreatWarningsAsErrors, LangVersion) come from `Directory.Build.props`; do not duplicate them.
6. Reference other modules only through their published contracts. Never reference another module's internals, and never create a reference cycle.
7. Expose DI registration through one `Add<Module>(this IServiceCollection)` extension; the Api and Worker hosts call it.
8. Mark implementation types `internal sealed`; make only contracts public.
9. Add a matching test project and a smoke test.
10. Run `dotnet build` and `dotnet test`; confirm no warnings.
