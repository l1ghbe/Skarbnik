# Skarbnik API image. Build context: repository root.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first, from project files only, so the layer is cached until a dependency changes.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/Api/Skarbnik.Api.csproj src/Api/
COPY src/Modules/Core/Skarbnik.Core.csproj src/Modules/Core/
COPY src/Modules/Corporate/Skarbnik.Corporate.csproj src/Modules/Corporate/
COPY src/Modules/Identity/Skarbnik.Identity.csproj src/Modules/Identity/
COPY src/Modules/FxRates/Skarbnik.FxRates.csproj src/Modules/FxRates/
RUN dotnet restore src/Api/Skarbnik.Api.csproj

COPY src/Api/ src/Api/
COPY src/Modules/ src/Modules/
RUN dotnet publish src/Api/Skarbnik.Api.csproj -c Release --no-restore -o /app

# Chiseled = no shell, no package manager, non-root user by default (SPEC §11).
# "-extra" adds tzdata (Europe/Warsaw business date, SPEC §6.1) and ICU.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra AS runtime
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Skarbnik.Api.dll"]
