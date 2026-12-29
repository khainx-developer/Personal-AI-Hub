# Build context is the repository root (see deploy/compose/core.compose.yml).
FROM mcr.microsoft.com/dotnet/sdk:10.0.100 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/PersonalAIHub.Domain/PersonalAIHub.Domain.csproj src/PersonalAIHub.Domain/
COPY src/PersonalAIHub.Application/PersonalAIHub.Application.csproj src/PersonalAIHub.Application/
COPY src/PersonalAIHub.Infrastructure/PersonalAIHub.Infrastructure.csproj src/PersonalAIHub.Infrastructure/
COPY src/PersonalAIHub.Migrator/PersonalAIHub.Migrator.csproj src/PersonalAIHub.Migrator/
RUN dotnet restore src/PersonalAIHub.Migrator/PersonalAIHub.Migrator.csproj
COPY src/ src/
RUN dotnet publish src/PersonalAIHub.Migrator/PersonalAIHub.Migrator.csproj -c Release -o /out --no-restore

# Infrastructure references the ASP.NET Core shared framework, so the runtime image is aspnet.
FROM mcr.microsoft.com/dotnet/aspnet:10.0.0 AS runtime
WORKDIR /app
COPY --from=build /out .
USER app
ENTRYPOINT ["dotnet", "PersonalAIHub.Migrator.dll"]
