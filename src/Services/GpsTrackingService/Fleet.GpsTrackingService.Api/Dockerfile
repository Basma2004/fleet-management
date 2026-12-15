# Build Stage
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /app

# Copy Solution & Directory.Build.props
COPY Directory.Build.props ./
COPY FleetManagement.sln ./

# Copy Project Files for Caching Restore Layers
COPY src/BuildingBlocks/Fleet.Shared.Domain/*.csproj ./src/BuildingBlocks/Fleet.Shared.Domain/
COPY src/BuildingBlocks/Fleet.Shared.Contracts/*.csproj ./src/BuildingBlocks/Fleet.Shared.Contracts/
COPY src/BuildingBlocks/Fleet.Shared.Messaging/*.csproj ./src/BuildingBlocks/Fleet.Shared.Messaging/
COPY src/BuildingBlocks/Fleet.Shared.Auth/*.csproj ./src/BuildingBlocks/Fleet.Shared.Auth/
COPY src/BuildingBlocks/Fleet.Shared.Observability/*.csproj ./src/BuildingBlocks/Fleet.Shared.Observability/

COPY src/Services/GpsTrackingService/Fleet.GpsTrackingService.Domain/*.csproj ./src/Services/GpsTrackingService/Fleet.GpsTrackingService.Domain/
COPY src/Services/GpsTrackingService/Fleet.GpsTrackingService.Application/*.csproj ./src/Services/GpsTrackingService/Fleet.GpsTrackingService.Application/
COPY src/Services/GpsTrackingService/Fleet.GpsTrackingService.Infrastructure/*.csproj ./src/Services/GpsTrackingService/Fleet.GpsTrackingService.Infrastructure/
COPY src/Services/GpsTrackingService/Fleet.GpsTrackingService.Api/*.csproj ./src/Services/GpsTrackingService/Fleet.GpsTrackingService.Api/

RUN dotnet restore src/Services/GpsTrackingService/Fleet.GpsTrackingService.Api/Fleet.GpsTrackingService.Api.csproj

# Copy all source files and publish
COPY src/ ./src/
RUN dotnet publish src/Services/GpsTrackingService/Fleet.GpsTrackingService.Api/Fleet.GpsTrackingService.Api.csproj -c Release -o /app/publish --no-restore

# Runtime Stage (Non-root ASP.NET 9 container)
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

COPY --from=build --chown=$APP_UID:$APP_UID /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "Fleet.GpsTrackingService.Api.dll"]
