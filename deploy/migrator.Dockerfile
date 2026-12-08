# Skarbnik migrator image: applies migrations and (from step 1.1b) seeds demo data, then exits.
# Build context: repository root.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/Migrator/Skarbnik.Migrator.csproj src/Migrator/
COPY src/Modules/Core/Skarbnik.Core.csproj src/Modules/Core/
COPY src/Modules/Corporate/Skarbnik.Corporate.csproj src/Modules/Corporate/
RUN dotnet restore src/Migrator/Skarbnik.Migrator.csproj

COPY src/Migrator/ src/Migrator/
COPY src/Modules/Core/ src/Modules/Core/
COPY src/Modules/Corporate/ src/Modules/Corporate/
RUN dotnet publish src/Migrator/Skarbnik.Migrator.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/runtime:10.0-noble-chiseled AS runtime
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "Skarbnik.Migrator.dll"]
