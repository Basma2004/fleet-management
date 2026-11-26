using Fleet.GpsTrackingService.Application.Services;
using Fleet.GpsTrackingService.Domain.Repositories;
using Fleet.GpsTrackingService.Infrastructure.Mqtt;
using Fleet.GpsTrackingService.Infrastructure.Persistence;
using Fleet.GpsTrackingService.Infrastructure.Persistence.Outbox;
using Fleet.GpsTrackingService.Infrastructure.Persistence.Repositories;
using Fleet.GpsTrackingService.Infrastructure.Services;
using Fleet.Shared.Messaging.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Fleet.GpsTrackingService.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddGpsTrackingInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");

        services.AddSingleton(_ =>
        {
            var dataSourceBuilder = new NpgsqlDataSourceBuilder(connectionString);
            dataSourceBuilder.UseNetTopologySuite();
            return dataSourceBuilder.Build();
        });

        services.AddDbContext<GpsDbContext>((sp, options) =>
        {
            var dataSource = sp.GetRequiredService<NpgsqlDataSource>();
            options.UseNpgsql(dataSource, npgsqlOptions =>
            {
                npgsqlOptions.UseNetTopologySuite();
                npgsqlOptions.MigrationsAssembly(typeof(GpsDbContext).Assembly.FullName);
                npgsqlOptions.EnableRetryOnFailure(maxRetryCount: 3);
            });
        });

        services.AddScoped<IGpsPingRepository, GpsPingRepository>();
        services.AddScoped<IVehiclePositionRepository, VehiclePositionRepository>();
        services.AddScoped<IGeofenceRepository, GeofenceRepository>();
        services.AddScoped<IVehicleGeofenceStateRepository, VehicleGeofenceStateRepository>();
        services.AddScoped<IOutboxStore, GpsOutboxStore>();
        services.AddScoped<IGeofenceEvaluator, GeofenceEvaluator>();

        services.Configure<MqttOptions>(opts =>
        {
            opts.Host = configuration["Mqtt:Host"] ?? opts.Host;
            if (int.TryParse(configuration["Mqtt:Port"], out var port))
                opts.Port = port;
            opts.ClientId = configuration["Mqtt:ClientId"] ?? opts.ClientId;
            if (bool.TryParse(configuration["Mqtt:Enabled"], out var enabled))
                opts.Enabled = enabled;
            if (int.TryParse(configuration["Mqtt:ReconnectDelaySeconds"], out var delay))
                opts.ReconnectDelaySeconds = delay;
        });

        services.AddHostedService<MqttSubscriberService>();

        return services;
    }
}
