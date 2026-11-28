using Fleet.Shared.Auth;
using Fleet.Shared.Messaging.Extensions;
using Fleet.Shared.Observability.Extensions;
using Fleet.Shared.Observability.Middleware;
using Fleet.VehicleService.Api.Middleware;
using Fleet.VehicleService.Api.Security;
using Fleet.VehicleService.Application.Services;
using Fleet.VehicleService.Application.Validators;
using Fleet.VehicleService.Infrastructure;
using Fleet.VehicleService.Infrastructure.Persistence;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// 0. SECURITY: Kestrel hardening (hide server banner, cap body/header sizes, slow-loris protection)
builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;                                   // don't advertise "Server: Kestrel"
    options.Limits.MaxRequestBodySize = 1 * 1024 * 1024;               // 1 MB (default is ~30 MB)
    options.Limits.MaxRequestHeadersTotalSize = 32 * 1024;             // 32 KB
    options.Limits.MaxRequestLineSize = 8 * 1024;                      // 8 KB
    options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(15);   // slow-loris protection
});

// 1. Observability: Serilog & OpenTelemetry
builder.Host.UseFleetObservability("vehicle-service");

// 2. Controllers & Swagger Documentation (Swagger is registered ONLY in Development)
builder.Services.AddControllers();

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(options =>
    {
        options.SwaggerDoc("v1", new OpenApiInfo
        {
            Title = "Fleet Vehicle Service API",
            Version = "v1",
            Description = "Vehicle Asset Management, Telematics Binding, and Maintenance History Service"
        });

        // Lets you paste a JWT in Swagger UI ("Authorize" button) to test secured endpoints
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

// 3. Exception Handling (RFC 7807)
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// 4. Infrastructure & Database
builder.Services.AddVehicleInfrastructure(builder.Configuration);

// 5. Messaging & Outbox Processor
builder.Services.AddFleetMessaging(builder.Configuration);

// 6. Application Layer Services & Validators
builder.Services.AddScoped<IVehicleAppService, VehicleAppService>();
builder.Services.AddValidatorsFromAssemblyContaining<CreateVehicleRequestValidator>();

// 7. Multi-Tenant / User Context
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();

// 8. Health Checks (Postgres & RabbitMQ)
builder.Services.AddFleetHealthChecks(builder.Configuration);

// 9. SECURITY: Authentication (JWT), Authorization (policies + tenant check), Rate limiting, CORS, HSTS
builder.Services.AddFleetJwtAuthentication(builder.Configuration, builder.Environment);
builder.Services.AddFleetAuthorization();
builder.Services.AddFleetRateLimiting(builder.Configuration);
builder.Services.AddFleetCors(builder.Configuration);
builder.Services.AddHsts(options =>
{
    options.MaxAge = TimeSpan.FromDays(365);
    options.IncludeSubDomains = true;
});

var app = builder.Build();

// Automatically apply pending EF Core migrations on container startup in Development ONLY
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<VehicleDbContext>();
    await dbContext.Database.MigrateAsync();
}

// ---------------- HTTP Pipeline (ORDER MATTERS) ----------------

// Security headers first so they are present on every response, including errors
app.UseMiddleware<SecurityHeadersMiddleware>();

// Correlation ID before the exception handler so error logs carry the correlation ID
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages();   // 401/403/404/429 with empty body -> RFC 7807 ProblemDetails

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    // Only enable when this service terminates TLS itself. Behind a TLS-terminating gateway/ingress
    // leave it false (default) or you'll get redirect loops. See SECURITY_CHANGES.md.
    if (app.Configuration.GetValue<bool>("Security:EnforceHttpsRedirection"))
        app.UseHttpsRedirection();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Vehicle Service API v1");
    });
}

app.UseRouting();

if (CorsExtensions.GetAllowedOrigins(app.Configuration).Length > 0)
    app.UseCors(CorsExtensions.PolicyName);

app.UseAuthentication();
app.UseRateLimiter();       // after authentication so limits are per-user; before authorization so 401/403 spam is limited too
app.UseAuthorization();

// Map Health & Readiness Probes (/health, /ready) -- intentionally anonymous for orchestrators
app.MapFleetHealthChecks();

// Map Controllers -- every controller endpoint requires an authenticated user + valid tenant by default
app.MapControllers().RequireAuthorization();

app.Run();

// Required for WebApplicationFactory in integration tests
public partial class Program { }
