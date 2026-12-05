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

COPY src/Services/FuelService/Fleet.FuelService.Domain/*.csproj ./src/Services/FuelService/Fleet.FuelService.Domain/
COPY src/Services/FuelService/Fleet.FuelService.Application/*.csproj ./src/Services/FuelService/Fleet.FuelService.Application/
COPY src/Services/FuelService/Fleet.FuelService.Infrastructure/*.csproj ./src/Services/FuelService/Fleet.FuelService.Infrastructure/
COPY src/Services/FuelService/Fleet.FuelService.Api/*.csproj ./src/Services/FuelService/Fleet.FuelService.Api/

RUN dotnet restore src/Services/FuelService/Fleet.FuelService.Api/Fleet.FuelService.Api.csproj

COPY src/ ./src/
RUN dotnet publish src/Services/FuelService/Fleet.FuelService.Api/Fleet.FuelService.Api.csproj -c Release -o /app/publish --no-restore

# Runtime Stage (Non-root ASP.NET 9 container)
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

COPY --from=build --chown=$APP_UID:$APP_UID /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "Fleet.FuelService.Api.dll"]
