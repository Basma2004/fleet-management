# Build Stage
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /app

COPY Directory.Build.props ./
COPY FleetManagement.sln ./

COPY src/BuildingBlocks/Fleet.Shared.Domain/*.csproj ./src/BuildingBlocks/Fleet.Shared.Domain/
COPY src/BuildingBlocks/Fleet.Shared.Contracts/*.csproj ./src/BuildingBlocks/Fleet.Shared.Contracts/
COPY src/BuildingBlocks/Fleet.Shared.Messaging/*.csproj ./src/BuildingBlocks/Fleet.Shared.Messaging/
COPY src/BuildingBlocks/Fleet.Shared.Auth/*.csproj ./src/BuildingBlocks/Fleet.Shared.Auth/
COPY src/BuildingBlocks/Fleet.Shared.Observability/*.csproj ./src/BuildingBlocks/Fleet.Shared.Observability/

COPY src/Services/TripService/Fleet.TripService.Domain/*.csproj ./src/Services/TripService/Fleet.TripService.Domain/
COPY src/Services/TripService/Fleet.TripService.Application/*.csproj ./src/Services/TripService/Fleet.TripService.Application/
COPY src/Services/TripService/Fleet.TripService.Infrastructure/*.csproj ./src/Services/TripService/Fleet.TripService.Infrastructure/
COPY src/Services/TripService/Fleet.TripService.Api/*.csproj ./src/Services/TripService/Fleet.TripService.Api/

RUN dotnet restore src/Services/TripService/Fleet.TripService.Api/Fleet.TripService.Api.csproj

COPY src/ ./src/
RUN dotnet publish src/Services/TripService/Fleet.TripService.Api/Fleet.TripService.Api.csproj -c Release -o /app/publish --no-restore

# Runtime Stage (Non-root ASP.NET 9 container)
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

COPY --from=build --chown=$APP_UID:$APP_UID /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "Fleet.TripService.Api.dll"]
