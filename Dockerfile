# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source

# Restore first, so editing code does not download every package again.
COPY global.json Directory.Build.props ./
COPY .config/ .config/
COPY src/Kunuz.Domain/*.csproj src/Kunuz.Domain/
COPY src/Kunuz.Application/*.csproj src/Kunuz.Application/
COPY src/Kunuz.Infrastructure/*.csproj src/Kunuz.Infrastructure/
COPY src/Kunuz.Api/*.csproj src/Kunuz.Api/
RUN dotnet restore src/Kunuz.Api && dotnet tool restore

COPY src/ src/
RUN dotnet publish src/Kunuz.Api -c Release --no-restore -o /out/api /p:UseAppHost=false

# The EF tooling builds the app's services, which need some connection string; it is never opened here.
FROM build AS bundle
RUN ConnectionStrings__DefaultConnection="Server=build-time-only" \
    dotnet ef migrations bundle -p src/Kunuz.Infrastructure -s src/Kunuz.Api --configuration Release -o /out/migrate

# One-off container: applies pending migrations, then exits (0 on success).
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS migrator
WORKDIR /app
COPY --from=bundle /out/migrate ./
USER $APP_UID
ENTRYPOINT ["./migrate"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS api
WORKDIR /app
COPY --from=build /out/api ./
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Kunuz.Api.dll"]
