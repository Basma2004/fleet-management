using System.Globalization;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using Fleet.Shared.Auth.Middleware;
using Fleet.Shared.Auth.Requirements;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace Fleet.Shared.Auth.Extensions;

/// <summary>
/// Shared security extensions for JWT Bearer authentication, RBAC + tenant authorization,
/// strict CORS, partitioned rate limiting, HSTS, and Kestrel request limits.
/// </summary>
public static class AuthServiceExtensions
{
    public const string CorsPolicyName = "FleetCors";
    public const string WriteRateLimitPolicy = "writes";
    public const string AuthRateLimitPolicy = "auth";

    private static readonly string[] AsymmetricAlgorithms =
    [
        SecurityAlgorithms.RsaSha256,
        SecurityAlgorithms.RsaSsaPssSha256,
        SecurityAlgorithms.EcdsaSha256
    ];

    private static readonly string[] SymmetricAlgorithms =
    [
        SecurityAlgorithms.HmacSha256
    ];

    /// <summary>
    /// Configures Kestrel limits to suppress the Server header and guard against
    /// oversized payloads, oversized headers, and slow-loris attacks.
    /// </summary>
    public static IWebHostBuilder ConfigureFleetKestrel(this IWebHostBuilder webHost)
    {
        ArgumentNullException.ThrowIfNull(webHost);

        return webHost.ConfigureKestrel(options =>
        {
            options.AddServerHeader = false;
            options.Limits.MaxRequestBodySize = 1 * 1024 * 1024;
            options.Limits.MaxRequestHeadersTotalSize = 32 * 1024;
            options.Limits.MaxRequestLineSize = 8 * 1024;
            options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(15);
        });
    }

    /// <summary>
    /// Registers JWT Bearer authentication (OIDC Authority OR HS256 SigningKey),
    /// tenant-enforced RBAC policies, strict CORS, rate limiting, and HSTS.
    /// </summary>
    public static IServiceCollection AddFleetSecurity(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        services.AddFleetAuth(configuration, environment);
        services.AddFleetCors(configuration);
        services.AddFleetRateLimiting(configuration);
        services.AddHsts(options =>
        {
            options.MaxAge = TimeSpan.FromDays(365);
            options.IncludeSubDomains = true;
        });

        services.AddExceptionHandler<FleetGlobalExceptionHandler>();
        services.AddProblemDetails();

        return services;
    }

    public static IServiceCollection AddFleetAuth(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddScoped<IAuthorizationHandler, TenantRequirementHandler>();

        var section = configuration.GetSection("Jwt");
        var authority = section["Authority"];
        var issuer = section["Issuer"];
        var audience = section["Audience"];
        var signingKey = section["SigningKey"];
        var roleClaimType = section["RoleClaimType"] is { Length: > 0 } rc ? rc : "role";

        var hasAuthority = !string.IsNullOrWhiteSpace(authority);
        var hasKey = !string.IsNullOrWhiteSpace(signingKey);

        if (string.IsNullOrWhiteSpace(audience))
            throw new InvalidOperationException("Jwt:Audience is required.");
        if (!hasAuthority && !hasKey)
            throw new InvalidOperationException("Configure either Jwt:Authority (OIDC) or Jwt:SigningKey (HS256 >= 32 bytes).");
        if (hasAuthority && hasKey)
            throw new InvalidOperationException("Configure either Jwt:Authority or Jwt:SigningKey, not both.");
        if (hasKey && Encoding.UTF8.GetByteCount(signingKey!) < 32)
            throw new InvalidOperationException("Jwt:SigningKey must be at least 32 bytes (256 bits).");
        if (hasKey && string.IsNullOrWhiteSpace(issuer))
            throw new InvalidOperationException("Jwt:Issuer is required when using Jwt:SigningKey.");

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.SaveToken = false;
                options.IncludeErrorDetails = environment.IsDevelopment();

                var tvp = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidAudience = audience,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    RequireSignedTokens = true,
                    ValidateIssuerSigningKey = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "sub",
                    RoleClaimType = roleClaimType
                };

                if (!string.IsNullOrWhiteSpace(issuer))
                    tvp.ValidIssuer = issuer;

                if (hasAuthority)
                {
                    options.Authority = authority;
                    options.RequireHttpsMetadata = !environment.IsDevelopment()
                        && !configuration.GetValue<bool>("Jwt:AllowHttpMetadata");
                    tvp.ValidAlgorithms = AsymmetricAlgorithms;
                }
                else
                {
                    tvp.IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey!));
                    tvp.ValidAlgorithms = SymmetricAlgorithms;
                }

                options.TokenValidationParameters = tvp;

                options.Events = new JwtBearerEvents
                {
                    OnAuthenticationFailed = ctx =>
                    {
                        var logger = ctx.HttpContext.RequestServices
                            .GetRequiredService<ILoggerFactory>().CreateLogger("Fleet.Security");
                        logger.LogWarning("JWT authentication failed ({ErrorType}) on {Method} {Path}",
                            ctx.Exception.GetType().Name, ctx.Request.Method, ctx.Request.Path.Value);
                        return Task.CompletedTask;
                    },
                    OnForbidden = ctx =>
                    {
                        var logger = ctx.HttpContext.RequestServices
                            .GetRequiredService<ILoggerFactory>().CreateLogger("Fleet.Security");
                        logger.LogWarning("Access forbidden for user {UserId} on {Method} {Path}",
                            ctx.Principal?.FindFirst("sub")?.Value, ctx.Request.Method, ctx.Request.Path.Value);
                        return Task.CompletedTask;
                    }
                };
            });

        services.AddAuthorizationBuilder()
            .SetDefaultPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new TenantRequirement())
                .Build())
            // Permission-based policies (enforcing authenticated JWT + valid tenant + role claim)
            .AddPolicy(Policies.ViewLiveMap, p => p
                .RequireAuthenticatedUser()
                .AddRequirements(new TenantRequirement())
                .RequireAssertion(ctx => HasAnyRole(
                    ctx.User,
                    Roles.SystemAdmin,
                    Roles.CompanyAdmin,
                    Roles.FleetManager,
                    Roles.MaintenanceManager)))
            .AddPolicy(Policies.ReviewAlerts, p => p
                .RequireAuthenticatedUser()
                .AddRequirements(new TenantRequirement())
                .RequireAssertion(ctx => HasAnyRole(
                    ctx.User,
                    Roles.SystemAdmin,
                    Roles.CompanyAdmin,
                    Roles.FleetManager,
                    Roles.MaintenanceManager)))
            .AddPolicy(Policies.ManageVehiclesAndDrivers, p => p
                .RequireAuthenticatedUser()
                .AddRequirements(new TenantRequirement())
                .RequireAssertion(ctx => HasAnyRole(
                    ctx.User,
                    Roles.SystemAdmin,
                    Roles.CompanyAdmin,
                    Roles.FleetManager)))
            .AddPolicy(Policies.LogMaintenance, p => p
                .RequireAuthenticatedUser()
                .AddRequirements(new TenantRequirement())
                .RequireAssertion(ctx => HasAnyRole(
                    ctx.User,
                    Roles.SystemAdmin,
                    Roles.CompanyAdmin,
                    Roles.MaintenanceManager)))
            .AddPolicy(Policies.ManageUsersAndRoles, p => p
                .RequireAuthenticatedUser()
                .AddRequirements(new TenantRequirement())
                .RequireAssertion(ctx => HasAnyRole(
                    ctx.User,
                    Roles.SystemAdmin,
                    Roles.CompanyAdmin)))
            .AddPolicy(Policies.ViewAuditLogs, p => p
                .RequireAuthenticatedUser()
                .AddRequirements(new TenantRequirement())
                .RequireAssertion(ctx => HasAnyRole(
                    ctx.User,
                    Roles.SystemAdmin)))
            .AddPolicy(Policies.ManageCompanies, p => p
                .RequireAuthenticatedUser()
                .AddRequirements(new TenantRequirement())
                .RequireAssertion(ctx => HasAnyRole(
                    ctx.User,
                    Roles.SystemAdmin)))
            // Legacy role-based policies (backwards compatibility)
            .AddPolicy(Policies.RequireSystemAdmin, p => p
                .RequireAuthenticatedUser()
                .AddRequirements(new TenantRequirement())
                .RequireAssertion(ctx => HasAnyRole(ctx.User, Roles.SystemAdmin)))
            .AddPolicy(Policies.RequireCompanyAdmin, p => p
                .RequireAuthenticatedUser()
                .AddRequirements(new TenantRequirement())
                .RequireAssertion(ctx => HasAnyRole(ctx.User, Roles.CompanyAdmin, Roles.SystemAdmin)))
            .AddPolicy(Policies.RequireFleetManager, p => p
                .RequireAuthenticatedUser()
                .AddRequirements(new TenantRequirement())
                .RequireAssertion(ctx => HasAnyRole(ctx.User, Roles.FleetManager, Roles.CompanyAdmin, Roles.SystemAdmin)))
            .AddPolicy(Policies.RequireDispatcher, p => p
                .RequireAuthenticatedUser()
                .AddRequirements(new TenantRequirement())
                .RequireAssertion(ctx => HasAnyRole(ctx.User, Roles.Dispatcher, Roles.FleetManager, Roles.CompanyAdmin, Roles.SystemAdmin)))
            .AddPolicy(Policies.RequireMaintenancePlanner, p => p
                .RequireAuthenticatedUser()
                .AddRequirements(new TenantRequirement())
                .RequireAssertion(ctx => HasAnyRole(ctx.User, Roles.MaintenancePlanner, Roles.MaintenanceManager, Roles.CompanyAdmin, Roles.SystemAdmin)))
            .AddPolicy(Policies.RequireComplianceOfficer, p => p
                .RequireAuthenticatedUser()
                .AddRequirements(new TenantRequirement())
                .RequireAssertion(ctx => HasAnyRole(ctx.User, Roles.ComplianceOfficer, Roles.MaintenanceManager, Roles.FleetManager, Roles.CompanyAdmin, Roles.SystemAdmin)))
            .AddPolicy(Policies.RequireFleetAccess, p => p
                .RequireAuthenticatedUser()
                .AddRequirements(new TenantRequirement())
                .RequireAssertion(ctx => HasAnyRole(
                    ctx.User,
                    Roles.Driver,
                    Roles.Dispatcher,
                    Roles.MaintenancePlanner,
                    Roles.MaintenanceManager,
                    Roles.ComplianceOfficer,
                    Roles.FleetManager,
                    Roles.CompanyAdmin,
                    Roles.SystemAdmin)));

        return services;
    }

    public static string[] GetAllowedCorsOrigins(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
    }

    public static IServiceCollection AddFleetCors(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var origins = GetAllowedCorsOrigins(configuration);
        if (origins.Length == 0)
            return services;

        if (origins.Any(o => string.Equals(o.Trim(), "*", StringComparison.Ordinal)))
            throw new InvalidOperationException("Wildcard (*) CORS origins are not allowed. Configure explicit origins.");

        services.AddCors(options => options.AddPolicy(CorsPolicyName, policy => policy
            .WithOrigins(origins)
            .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
            .WithHeaders("Authorization", "Content-Type", "Idempotency-Key", "X-Correlation-ID")));

        return services;
    }

    public static IServiceCollection AddFleetRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var section = configuration.GetSection("RateLimiting");
        var permitPerMinute = section.GetValue("PermitLimitPerMinute", 120);
        var writePermitPerMinute = section.GetValue("WritePermitLimitPerMinute", 30);
        var authPermitPerMinute = section.GetValue("AuthPermitLimitPerMinute", 15);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
            {
                if (IsProbe(ctx.Request.Path))
                    return RateLimitPartition.GetNoLimiter("probe");

                return RateLimitPartition.GetFixedWindowLimiter(GetClientKey(ctx), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
            });

            options.AddPolicy(WriteRateLimitPolicy, ctx =>
                RateLimitPartition.GetFixedWindowLimiter(GetClientKey(ctx), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = writePermitPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true
                }));

            options.AddPolicy(AuthRateLimitPolicy, ctx =>
                RateLimitPartition.GetFixedWindowLimiter($"ip:{ctx.Connection.RemoteIpAddress}", _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = authPermitPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true
                }));

            options.OnRejected = async (context, ct) =>
            {
                var http = context.HttpContext;
                http.Response.StatusCode = StatusCodes.Status429TooManyRequests;

                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    http.Response.Headers["Retry-After"] =
                        ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                http.RequestServices.GetRequiredService<ILoggerFactory>()
                    .CreateLogger("Fleet.Security")
                    .LogWarning("Rate limit exceeded for {Client} on {Method} {Path}",
                        GetClientKey(http), http.Request.Method, http.Request.Path.Value);

                var problem = new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Too Many Requests",
                    Detail = "Rate limit exceeded. Please retry later.",
                    Instance = http.Request.Path
                };
                await http.Response.WriteAsJsonAsync(
                    problem,
                    (JsonSerializerOptions?)null,
                    "application/problem+json",
                    ct);
            };
        });

        return services;
    }

    public static bool HasAnyRole(ClaimsPrincipal user, params string[] allowedRoles)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(allowedRoles);

        return user.Claims.Any(claim =>
            (string.Equals(claim.Type, ClaimTypes.Role, StringComparison.Ordinal) ||
             string.Equals(claim.Type, "role", StringComparison.Ordinal) ||
             string.Equals(claim.Type, "roles", StringComparison.Ordinal)) &&
            allowedRoles.Contains(claim.Value, StringComparer.OrdinalIgnoreCase));
    }

    private static bool IsProbe(PathString path) =>
        path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWithSegments("/ready", StringComparison.OrdinalIgnoreCase);

    private static string GetClientKey(HttpContext ctx)
    {
        var userId = ctx.RequestServices.GetService<ICurrentUser>()?.UserId;
        return !string.IsNullOrWhiteSpace(userId)
            ? $"user:{userId}"
            : $"ip:{ctx.Connection.RemoteIpAddress}";
    }
}
