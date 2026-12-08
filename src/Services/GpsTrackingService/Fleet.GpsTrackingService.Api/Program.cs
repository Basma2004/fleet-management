using Fleet.GpsTrackingService.Api.Middleware;
using Fleet.GpsTrackingService.Application;
using Fleet.GpsTrackingService.Infrastructure;
using Fleet.GpsTrackingService.Infrastructure.Persistence;
using Fleet.Shared.Auth;
using Fleet.Shared.Messaging.Extensions;
using Fleet.Shared.Observability.Extensions;
using Fleet.Shared.Observability.Middleware;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// 1. Observability: Serilog & OpenTelemetry
builder.Host.UseFleetObservability("gps-tracking-service");

// 2. Controllers & Swagger Documentation
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "Fleet GPS & Live Tracking Service API",
        Version = "v1",
        Description = "Real-time MQTT GPS Ingestion, TimescaleDB Track History, PostGIS Nearby & Geofence Evaluation"
    });
});

// 3. Exception Handling (RFC 7807)
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// 4. Infrastructure (TimescaleDB + PostGIS + Dapper + MQTT Subscriber)
builder.Services.AddGpsTrackingInfrastructure(builder.Configuration);

// 5. Messaging & Outbox Processor
builder.Services.AddFleetMessaging(builder.Configuration);

// 6. Application Services & Validators
builder.Services.AddGpsTrackingApplication();

// 7. Multi-Tenant / User Context
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();

// 8. Health Checks (Postgres & RabbitMQ)
builder.Services.AddFleetHealthChecks(builder.Configuration);

var app = builder.Build();

// Automatically apply pending EF Core + TimescaleDB migrations on startup in Development
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<GpsDbContext>();
    await dbContext.Database.MigrateAsync();
}

// Swagger UI in Development
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "GPS Tracking Service API v1");
    });
}

// Exception Handling & Correlation ID Tracking
app.UseExceptionHandler();
app.UseMiddleware<CorrelationIdMiddleware>();

app.UseRouting();

app.MapFleetHealthChecks();
app.MapControllers();

app.Run();

// Required for WebApplicationFactory in integration tests
public partial class Program { }
