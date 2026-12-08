using Fleet.DriverService.Api.Middleware;
using Fleet.DriverService.Application.Services;
using Fleet.DriverService.Application.Validators;
using Fleet.DriverService.Infrastructure;
using Fleet.DriverService.Infrastructure.Persistence;
using Fleet.Shared.Auth;
using Fleet.Shared.Messaging.Extensions;
using Fleet.Shared.Observability.Extensions;
using Fleet.Shared.Observability.Middleware;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Fleet.DriverService.Infrastructure.Messaging;
var builder = WebApplication.CreateBuilder(args);

// 1. Observability: Serilog & OpenTelemetry
builder.Host.UseFleetObservability("driver-service");

// 2. Controllers & Swagger Documentation
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "Fleet Driver Service API",
        Version = "v1",
        Description = "Driver Profile Management, License Validation, and Availability State Machine Service"
    });
});

// 3. Exception Handling (RFC 7807)
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// 4. Infrastructure & Database
builder.Services.AddDriverInfrastructure(builder.Configuration);

// 5. Messaging & Outbox Processor
// 5. Messaging & Outbox Processor (plus Trip lifecycle consumers)
builder.Services.AddFleetMessaging(builder.Configuration, x =>
{
    x.AddConsumer<DriverAssignedToTripConsumer>();
    x.AddConsumer<TripCompletedConsumer>();
});
// 6. Application Layer Services & Validators
builder.Services.AddScoped<IDriverAppService, DriverAppService>();
builder.Services.AddValidatorsFromAssemblyContaining<CreateDriverRequestValidator>();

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
    var dbContext = scope.ServiceProvider.GetRequiredService<DriverDbContext>();
    await dbContext.Database.MigrateAsync();
}

// HTTP Pipeline Configuration
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Driver Service API v1");
    });
}

// Exception Handling & Correlation ID Tracking
app.UseExceptionHandler();
app.UseMiddleware<CorrelationIdMiddleware>();

app.UseRouting();

// Map Health & Readiness Probes (/health, /ready)
app.MapFleetHealthChecks();

// Map Controllers
app.MapControllers();

app.Run();

// Required for WebApplicationFactory in integration tests
public partial class Program { }
