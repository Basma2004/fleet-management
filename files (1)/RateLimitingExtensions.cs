using System.Globalization;
using System.Text.Json;
using System.Threading.RateLimiting;
using Fleet.Shared.Auth;
using Microsoft.AspNetCore.Mvc;

namespace Fleet.VehicleService.Api.Security;

public static class RateLimitingExtensions
{
    /// <summary>Stricter limit for state-changing endpoints: [EnableRateLimiting(RateLimitingExtensions.WritePolicy)]</summary>
    public const string WritePolicy = "writes";

    public static IServiceCollection AddFleetRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("RateLimiting");
        var permitPerMinute = section.GetValue("PermitLimitPerMinute", 120);
        var writePermitPerMinute = section.GetValue("WritePermitLimitPerMinute", 30);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // Global limit for every request (per user, or per IP when unauthenticated)
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
            {
                if (IsProbe(ctx.Request.Path))
                    return RateLimitPartition.GetNoLimiter("probe"); // orchestrator health probes are never throttled

                return RateLimitPartition.GetFixedWindowLimiter(GetClientKey(ctx), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
            });

            // Extra, stricter limit for write endpoints
            options.AddPolicy(WritePolicy, ctx =>
                RateLimitPartition.GetFixedWindowLimiter(GetClientKey(ctx), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = writePermitPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true
                }));

            options.OnRejected = async (context, ct) =>
            {
                var http = context.HttpContext;
                http.Response.StatusCode = StatusCodes.Status429TooManyRequests;

                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    http.Response.Headers["Retry-After"] =
                        ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);

                http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Fleet.Security")
                    .LogWarning("Rate limit exceeded for {Client} on {Method} {Path}",
                        GetClientKey(http), http.Request.Method, http.Request.Path.Value);

                var problem = new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Too Many Requests",
                    Detail = "Rate limit exceeded. Please retry later.",
                    Instance = http.Request.Path
                };
                await http.Response.WriteAsJsonAsync(problem, (JsonSerializerOptions?)null, "application/problem+json", ct);
            };
        });

        return services;
    }

    private static bool IsProbe(PathString path) =>
        path.StartsWithSegments("/health") || path.StartsWithSegments("/ready");

    // Authenticated -> limit per user. Anonymous -> limit per remote IP.
    // NOTE: behind a reverse proxy RemoteIpAddress is the proxy's IP unless ForwardedHeaders is configured.
    private static string GetClientKey(HttpContext ctx)
    {
        var userId = ctx.RequestServices.GetService<ICurrentUser>()?.UserId;
        return !string.IsNullOrWhiteSpace(userId)
            ? $"user:{userId}"
            : $"ip:{ctx.Connection.RemoteIpAddress}";
    }
}
