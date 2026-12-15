using Polly;
using Polly.CircuitBreaker;
using Polly.Extensions.Http;
using Polly.Retry;
using Fleet.FuelService.Application.Interfaces;
using Fleet.FuelService.Application.Services;
using Fleet.FuelService.Domain.Repositories;
using Fleet.FuelService.Infrastructure.Detectors;
using Fleet.FuelService.Infrastructure.Http;
using Fleet.FuelService.Infrastructure.Mqtt;
using Fleet.FuelService.Infrastructure.Persistence;
using Fleet.FuelService.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;


namespace Fleet.FuelService.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddFuelInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // DB
        services.AddDbContext<FuelDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("DefaultConnection")));

        // Repositories
        services.AddScoped<IObdReadingRepository, ObdReadingRepository>();
        services.AddScoped<IFuelAlertRepository, FuelAlertRepository>();
        services.AddScoped<IVehicleIdMappingRepository, VehicleIdMappingRepository>();

        // Application services
        services.AddScoped<ObdIngestionService>();
        services.AddScoped<FuelAlertService>();

        // ML options
        services.Configure<MlOptions>(configuration.GetSection("Ml"));
        services.Configure<MqttOptions>(configuration.GetSection("Mqtt"));

        // Ingestion config: defaults, with the ML switches taken from the "Ml" section (Ml__Enabled, Ml__WriteAlerts)
        services.AddSingleton(sp =>
        {
            var ml = sp.GetRequiredService<IOptions<MlOptions>>().Value;
            return FuelServiceConfigDefaults.Default with { MlEnabled = ml.Enabled, MlWriteAlerts = ml.WriteAlerts };
        });

        // Rule-based detector (always registered)
        services.AddScoped<IAnomalyDetector, RuleBasedAnomalyDetector>();

        // ML sidecar HTTP client with Polly and internal API key authentication
        var mlSection = configuration.GetSection("Ml");
        var sidecarUrl = mlSection["SidecarUrl"] ?? "http://localhost:8001";
        var timeoutMs = int.TryParse(mlSection["TimeoutMs"], out var t) ? t : 500;
        var internalApiKey = configuration["InternalApi:ApiKey"];

        services.AddHttpClient<IMlSidecarClient, MlSidecarHttpClient>(client =>
        {
            client.BaseAddress = new Uri(sidecarUrl);
            client.Timeout = TimeSpan.FromMilliseconds(timeoutMs * 3); // outer timeout
            if (!string.IsNullOrWhiteSpace(internalApiKey))
            {
                client.DefaultRequestHeaders.Add("X-Internal-Api-Key", internalApiKey);
            }
        })
        .AddPolicyHandler(GetRetryPolicy())
        .AddPolicyHandler(GetCircuitBreakerPolicy());

        // ML detector (always registered — shadow mode controlled by MlOptions)
        services.AddScoped<IAnomalyDetector, MlAnomalyDetector>();

        // MQTT consumer (singleton)
        services.AddSingleton(sp =>
        {
            var opts = new MqttOptions
            {
                Host = configuration["Mqtt:Host"] ?? "localhost",
                Port = int.TryParse(configuration["Mqtt:Port"], out var p) ? p : 1883,
                Username = configuration["Mqtt:Username"],
                Password = configuration["Mqtt:Password"],
                UseTls = bool.TryParse(configuration["Mqtt:UseTls"], out var tls) && tls,
            };
            return opts;
        });

        return services;
    }

    private static AsyncRetryPolicy<HttpResponseMessage> GetRetryPolicy()
        => HttpPolicyExtensions
            .HandleTransientHttpError()
            .WaitAndRetryAsync(2, attempt => TimeSpan.FromMilliseconds(100 * attempt));

    private static AsyncCircuitBreakerPolicy<HttpResponseMessage> GetCircuitBreakerPolicy()
        => HttpPolicyExtensions
            .HandleTransientHttpError()
            .CircuitBreakerAsync(3, TimeSpan.FromSeconds(30));
}
