using Fleet.FuelService.Infrastructure;
using Fleet.FuelService.Infrastructure.Persistence;
using Fleet.Shared.Auth.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// 0. Kestrel hardening
builder.WebHost.ConfigureFleetKestrel();

// 1. Infrastructure
builder.Services.AddFuelInfrastructure(builder.Configuration);

// 2. Controllers & Swagger (Development only)
builder.Services.AddControllers();
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(options =>
    {
        options.SwaggerDoc("v1", new OpenApiInfo { Title = "Fleet Fuel & OBD Service", Version = "v1" });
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

// 3. Shared Security (JWT Auth, RBAC + Tenant Enforcement, Strict CORS, Rate Limiting, HSTS, Exception Handler)
builder.Services.AddFleetSecurity(builder.Configuration, builder.Environment);

var app = builder.Build();

// Auto-migrate on startup in Development ONLY (and only for relational providers)
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<FuelDbContext>();
    if (db.Database.IsRelational())
        await db.Database.MigrateAsync();
}

// Hardened HTTP Pipeline
app.UseFleetSecurityHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseFleetHstsAndHttps();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "Fuel Service v1"));
}

app.UseRouting();
app.UseFleetAuth();

app.MapGet("/health", () => Results.Ok(new { status = "healthy", service = "fuel-service" }))
    .AllowAnonymous();

app.MapControllers().RequireAuthorization();

app.Run();

public partial class Program { }
