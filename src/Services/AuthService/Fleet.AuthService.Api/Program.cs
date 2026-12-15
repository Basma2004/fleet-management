using Fleet.AuthService.Application.Security;
using Fleet.AuthService.Infrastructure;
using Fleet.AuthService.Infrastructure.Persistence;
using Fleet.Shared.Auth.Extensions;
using Fleet.Shared.Observability.Extensions;
using Fleet.Shared.Observability.Middleware;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// 0. Kestrel hardening (hide Server banner, body/header limits, slow-loris timeout)
builder.WebHost.ConfigureFleetKestrel();

// 1. Observability
builder.Host.UseFleetObservability("auth-service");

// 2. Controllers & Swagger (Development only)
builder.Services.AddControllers();
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(options =>
    {
        options.SwaggerDoc("v1", new OpenApiInfo
        {
            Title = "Fleet Identity & Security Service API",
            Version = "v1",
            Description = "Authentication, RBAC User Management, MFA, Security Detections, and Append-Only Audit Logs"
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

// 4. Auth Infrastructure & Persistence
builder.Services.AddAuthInfrastructure(builder.Configuration);

// 5. Health Checks (Postgres)
builder.Services.AddHealthChecks()
    .AddNpgSql(
        builder.Configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required."),
        name: "postgres",
        tags: ["ready"]);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
    await db.Database.EnsureCreatedAsync();

    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("AuthDbSeeder");
    await AuthDbSeeder.SeedDevelopmentAsync(db, hasher, app.Configuration, logger);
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
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Auth & Security Service API v1");
    });
}

app.UseRouting();
app.UseFleetAuth();

// Anonymous liveness/readiness probes for Docker/orchestrators
app.MapFleetHealthChecks();

// All controllers require authenticated JWT + valid tenant by default
app.MapControllers().RequireAuthorization();

app.Run();

public partial class Program { }
