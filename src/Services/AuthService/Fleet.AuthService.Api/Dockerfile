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

COPY src/Services/AuthService/Fleet.AuthService.Domain/*.csproj ./src/Services/AuthService/Fleet.AuthService.Domain/
COPY src/Services/AuthService/Fleet.AuthService.Application/*.csproj ./src/Services/AuthService/Fleet.AuthService.Application/
COPY src/Services/AuthService/Fleet.AuthService.Infrastructure/*.csproj ./src/Services/AuthService/Fleet.AuthService.Infrastructure/
COPY src/Services/AuthService/Fleet.AuthService.Api/*.csproj ./src/Services/AuthService/Fleet.AuthService.Api/

RUN dotnet restore src/Services/AuthService/Fleet.AuthService.Api/Fleet.AuthService.Api.csproj

COPY src/ ./src/
RUN dotnet publish src/Services/AuthService/Fleet.AuthService.Api/Fleet.AuthService.Api.csproj -c Release -o /app/publish --no-restore

# Runtime Stage (Non-root ASP.NET 9 container)
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

COPY --from=build --chown=$APP_UID:$APP_UID /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "Fleet.AuthService.Api.dll"]
