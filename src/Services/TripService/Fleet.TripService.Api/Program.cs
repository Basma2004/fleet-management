using Fleet.Shared.Auth;
using Fleet.Shared.Messaging.Extensions;
using Fleet.Shared.Observability.Extensions;
using Fleet.Shared.Observability.Middleware;
using Fleet.TripService.Api.Middleware;
using Fleet.TripService.Application;
using Fleet.TripService.Infrastructure;
using Fleet.TripService.Infrastructure.Messaging;
using Fleet.TripService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using MassTransit;
var builder = WebApplication.CreateBuilder(args);

// 1. Observability: Serilog & OpenTelemetry
builder.Host.UseFleetObservability("trip-service");

// 2. Controllers & Swagger Documentation
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "Fleet Trip Management Service API",
        Version = "v1",
        Description = "Hybrid Trip Lifecycle (Scheduled & AutoRecorded), Driver/Vehicle Assignment, Conflict Detection & Suggestions"
    });
});

// 3. Exception Handling (RFC 7807)
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// 4. Infrastructure (PostgreSQL EF Core + Polly HTTP Clients + TripLifecycleOptions)
builder.Services.AddTripInfrastructure(builder.Configuration);

// 5. Messaging, Outbox & Hybrid Trip Lifecycle GPS Position Consumer
builder.Services.AddFleetMessaging(builder.Configuration, x =>
{
    x.AddConsumer<VehiclePositionUpdatedConsumer, VehiclePositionUpdatedConsumerDefinition>();
});

// 6. Application Services & Validators
builder.Services.AddTripApplication();

// 7. Multi-Tenant / User Context
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();

// 8. Health Checks (Postgres & RabbitMQ)
builder.Services.AddFleetHealthChecks(builder.Configuration);

var app = builder.Build();

// Automatically apply pending EF Core migrations on startup in Development
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<TripDbContext>();
    await dbContext.Database.MigrateAsync();
}

// Swagger UI in Development
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Trip Service API v1");
    });
}

app.UseExceptionHandler();
app.UseMiddleware<CorrelationIdMiddleware>();

app.UseRouting();

app.MapFleetHealthChecks();
app.MapControllers();

app.Run();

// Required for WebApplicationFactory in integration tests
public partial class Program { }
