using Fleet.Shared.Messaging.Outbox;
using Fleet.TripService.Application.Clients;
using Fleet.TripService.Application.Configuration;
using Fleet.TripService.Domain.Repositories;
using Fleet.TripService.Infrastructure.Clients;
using Fleet.TripService.Infrastructure.Persistence;
using Fleet.TripService.Infrastructure.Persistence.Outbox;
using Fleet.TripService.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Polly;
using Polly.Extensions.Http;
using Polly.CircuitBreaker;
using Polly.Retry;

namespace Fleet.TripService.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddTripInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");

        services.AddDbContext<TripDbContext>(options =>
        {
            options.UseNpgsql(connectionString, npgsqlOptions =>
            {
                npgsqlOptions.MigrationsAssembly(typeof(TripDbContext).Assembly.FullName);
                npgsqlOptions.EnableRetryOnFailure(maxRetryCount: 3);
            });
        });

        services.AddScoped<ITripRepository, TripRepository>();
        services.AddScoped<IOutboxStore, TripOutboxStore>();

        // Bind Hybrid Trip Lifecycle thresholds
        services.Configure<TripLifecycleOptions>(opts =>
        {
            if (double.TryParse(configuration["TripLifecycle:MovementSpeedThresholdKph"], out var speed))
                opts.MovementSpeedThresholdKph = speed;
            if (TimeSpan.TryParse(configuration["TripLifecycle:ScheduledStartGraceWindow"], out var grace))
                opts.ScheduledStartGraceWindow = grace;
            if (double.TryParse(configuration["TripLifecycle:ArrivalRadiusMeters"], out var radius))
                opts.ArrivalRadiusMeters = radius;
            if (int.TryParse(configuration["TripLifecycle:ScheduledArrivalIgnitionOffMinutes"], out var schedOff))
                opts.ScheduledArrivalIgnitionOffMinutes = schedOff;
            if (int.TryParse(configuration["TripLifecycle:ScheduledArrivalIgnitionOnMinutes"], out var schedOn))
                opts.ScheduledArrivalIgnitionOnMinutes = schedOn;
            if (int.TryParse(configuration["TripLifecycle:AutoTripIdleCompleteMinutes"], out var autoOff))
                opts.AutoTripIdleCompleteMinutes = autoOff;
            if (int.TryParse(configuration["TripLifecycle:AutoTripIdleIgnitionOnCompleteMinutes"], out var autoOn))
                opts.AutoTripIdleIgnitionOnCompleteMinutes = autoOn;
        });

        var internalApiKey = configuration["InternalApi:ApiKey"];
        var driverUrl = configuration["ServiceUrls:DriverService"] ?? "http://localhost:5102";
        var gpsUrl = configuration["ServiceUrls:GpsService"] ?? "http://localhost:5103";
        var vehicleUrl = configuration["ServiceUrls:VehicleService"] ?? "http://localhost:5101";

        services.AddHttpClient<IDriverServiceClient, DriverServiceHttpClient>(client =>
        {
            client.BaseAddress = new Uri(driverUrl);
            if (!string.IsNullOrWhiteSpace(internalApiKey))
                client.DefaultRequestHeaders.Add("X-Internal-Api-Key", internalApiKey);
        })
        .AddPolicyHandler(GetRetryPolicy())
        .AddPolicyHandler(GetCircuitBreakerPolicy());

        services.AddHttpClient<IGpsServiceClient, GpsServiceHttpClient>(client =>
        {
            client.BaseAddress = new Uri(gpsUrl);
            if (!string.IsNullOrWhiteSpace(internalApiKey))
                client.DefaultRequestHeaders.Add("X-Internal-Api-Key", internalApiKey);
        })
        .AddPolicyHandler(GetRetryPolicy())
        .AddPolicyHandler(GetCircuitBreakerPolicy());

        services.AddHttpClient<IVehicleServiceClient, VehicleServiceHttpClient>(client =>
        {
            client.BaseAddress = new Uri(vehicleUrl);
            if (!string.IsNullOrWhiteSpace(internalApiKey))
                client.DefaultRequestHeaders.Add("X-Internal-Api-Key", internalApiKey);
        })
        .AddPolicyHandler(GetRetryPolicy())
        .AddPolicyHandler(GetCircuitBreakerPolicy());

        return services;
    }

    private static AsyncRetryPolicy<HttpResponseMessage> GetRetryPolicy() =>
      HttpPolicyExtensions
          .HandleTransientHttpError()
          .WaitAndRetryAsync(3, attempt => TimeSpan.FromMilliseconds(200 * attempt));

    private static AsyncCircuitBreakerPolicy<HttpResponseMessage> GetCircuitBreakerPolicy() =>
        HttpPolicyExtensions
            .HandleTransientHttpError()
            .CircuitBreakerAsync(5, TimeSpan.FromSeconds(30));
}
