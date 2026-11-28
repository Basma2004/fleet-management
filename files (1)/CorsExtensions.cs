namespace Fleet.VehicleService.Api.Security;

/// <summary>
/// CORS is OFF unless Cors:AllowedOrigins is configured (browsers then block cross-origin calls = secure default).
/// Wildcard origins are rejected on purpose.
/// </summary>
public static class CorsExtensions
{
    public const string PolicyName = "FleetCors";

    public static string[] GetAllowedOrigins(IConfiguration configuration) =>
        configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();

    public static IServiceCollection AddFleetCors(this IServiceCollection services, IConfiguration configuration)
    {
        var origins = GetAllowedOrigins(configuration);
        if (origins.Length == 0)
            return services;

        if (origins.Any(o => o.Trim() == "*"))
            throw new InvalidOperationException("Wildcard (*) CORS origins are not allowed. List explicit origins.");

        services.AddCors(options => options.AddPolicy(PolicyName, policy => policy
            .WithOrigins(origins)
            .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
            .WithHeaders("Authorization", "Content-Type", "Idempotency-Key")));

        return services;
    }
}
