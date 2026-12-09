# Skarbnik migrator image: applies migrations, loads fallback FX rates, creates accounts, seeds demo data, then exits.
# Build context: repository root.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/Migrator/Skarbnik.Migrator.csproj src/Migrator/
COPY src/Modules/Core/Skarbnik.Core.csproj src/Modules/Core/
COPY src/Modules/Corporate/Skarbnik.Corporate.csproj src/Modules/Corporate/
COPY src/Modules/FxRates/Skarbnik.FxRates.csproj src/Modules/FxRates/
COPY src/Modules/Identity/Skarbnik.Identity.csproj src/Modules/Identity/
RUN dotnet restore src/Migrator/Skarbnik.Migrator.csproj

COPY src/Migrator/ src/Migrator/
COPY src/Modules/Core/ src/Modules/Core/
COPY src/Modules/Corporate/ src/Modules/Corporate/
COPY src/Modules/FxRates/ src/Modules/FxRates/
COPY src/Modules/Identity/ src/Modules/Identity/
RUN dotnet publish src/Migrator/Skarbnik.Migrator.csproj -c Release --no-restore -o /app

# aspnet (not runtime): the FxRates module uses the ASP.NET Core shared framework.
# "-extra" adds tzdata (Europe/Warsaw business date, SPEC §6.1) and ICU.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra AS runtime
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "Skarbnik.Migrator.dll"]
