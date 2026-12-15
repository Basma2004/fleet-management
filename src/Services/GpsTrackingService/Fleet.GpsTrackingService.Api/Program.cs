using Fleet.GpsTrackingService.Application;
using Fleet.GpsTrackingService.Infrastructure;
using Fleet.GpsTrackingService.Infrastructure.Persistence;
using Fleet.Shared.Auth.Extensions;
using Fleet.Shared.Messaging.Extensions;
using Fleet.Shared.Observability.Extensions;
using Fleet.Shared.Observability.Middleware;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// 0. Kestrel hardening
builder.WebHost.ConfigureFleetKestrel();

// 1. Observability: Serilog & OpenTelemetry
builder.Host.UseFleetObservability("gps-tracking-service");

// 2. Controllers & Swagger Documentation (Development only)
builder.Services.AddControllers();
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(options =>
    {
        options.SwaggerDoc("v1", new OpenApiInfo
        {
            Title = "Fleet GPS & Live Tracking Service API",
            Version = "v1",
            Description = "Real-time MQTT GPS Ingestion, TimescaleDB Track History, PostGIS Nearby & Geofence Evaluation"
        });
        options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
        {
            Name = "Authorization",
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description = "Paste a valid JWT (without the 'Bearer ' prefix)."
        });
        options.AddSecurityRequirement(new OpenApiSecurityRequirement
        {
            {
                new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
                },
                Array.Empty<string>()
            }
        });
    });
}

// 3. Shared Security (JWT Auth, RBAC + Tenant Enforcement, CORS, Rate Limiting, HSTS, Exception Handler)
builder.Services.AddFleetSecurity(builder.Configuration, builder.Environment);

// 4. Infrastructure (TimescaleDB + PostGIS + Dapper + MQTT Subscriber)
builder.Services.AddGpsTrackingInfrastructure(builder.Configuration);

// 5. Messaging & Outbox Processor
builder.Services.AddFleetMessaging(builder.Configuration);

// 6. Application Services & Validators
builder.Services.AddGpsTrackingApplication();

// 7. Health Checks (Postgres & RabbitMQ)
builder.Services.AddFleetHealthChecks(builder.Configuration);

var app = builder.Build();

// Automatically apply pending EF Core + TimescaleDB migrations on startup in Development ONLY
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<GpsDbContext>();
    await dbContext.Database.MigrateAsync();
}

// Hardened HTTP Pipeline
app.UseFleetSecurityHeaders();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseFleetHstsAndHttps();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "GPS Tracking Service API v1");
    });
}

app.UseRouting();
app.UseFleetAuth();

app.MapFleetHealthChecks();
app.MapControllers().RequireAuthorization();

app.Run();

// Required for WebApplicationFactory in integration tests
public partial class Program { }
