using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace Fleet.VehicleService.Api.Security;

/// <summary>
/// JWT Bearer authentication. Supports EITHER:
///   - Jwt:Authority   (OIDC provider: Keycloak / Azure AD / IdentityServer ... keys fetched from its metadata), OR
///   - Jwt:SigningKey  (symmetric HS256 key shared with the internal auth service).
/// All secrets must come from environment variables / user-secrets, never from committed files.
/// </summary>
public static class JwtAuthenticationExtensions
{
    public static IServiceCollection AddFleetJwtAuthentication(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment env)
    {
        var section = configuration.GetSection("Jwt");
        var authority = section["Authority"];
        var issuer = section["Issuer"];
        var audience = section["Audience"];
        var signingKey = section["SigningKey"];
        var roleClaimType = section["RoleClaimType"] is { Length: > 0 } rc ? rc : "role";

        var hasAuthority = !string.IsNullOrWhiteSpace(authority);
        var hasKey = !string.IsNullOrWhiteSpace(signingKey);

        // Fail fast at startup instead of silently running with weak/no validation
        if (string.IsNullOrWhiteSpace(audience))
            throw new InvalidOperationException("Jwt:Audience is required.");
        if (!hasAuthority && !hasKey)
            throw new InvalidOperationException("Configure Jwt:Authority (OIDC) or Jwt:SigningKey (symmetric).");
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
                options.MapInboundClaims = false;   // keep claim names as issued ("sub", "role", ...) - no legacy remapping
                options.SaveToken = false;          // don't keep raw token in the auth ticket
                options.IncludeErrorDetails = env.IsDevelopment(); // no verbose WWW-Authenticate details in prod

                var tvp = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidAudience = audience,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    RequireSignedTokens = true,                    // rejects alg=none / unsigned tokens
                    ValidateIssuerSigningKey = true,
                    ClockSkew = TimeSpan.FromSeconds(30),          // default is 5 minutes
                    NameClaimType = "sub",
                    RoleClaimType = roleClaimType
                };

                if (!string.IsNullOrWhiteSpace(issuer))
                    tvp.ValidIssuer = issuer;

                if (hasAuthority)
                {
                    options.Authority = authority;
                    options.RequireHttpsMetadata = !env.IsDevelopment();
                    // Asymmetric algorithms only: blocks HS256-with-public-key confusion attacks
                    tvp.ValidAlgorithms = new[]
                    {
                        SecurityAlgorithms.RsaSha256,
                        SecurityAlgorithms.RsaSsaPssSha256,
                        SecurityAlgorithms.EcdsaSha256
                    };
                }
                else
                {
                    tvp.IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey!));
                    tvp.ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 };
                }

                options.TokenValidationParameters = tvp;

                // Security audit logging (never log the token itself)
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

        return services;
    }
}
