using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Fleet.DriverService.Domain.Repositories;
using Fleet.DriverService.Infrastructure.Persistence;
using Fleet.DriverService.Infrastructure.Persistence.Outbox;
using Fleet.DriverService.Infrastructure.Persistence.Repositories;
using Fleet.Shared.Messaging.Outbox;

namespace Fleet.DriverService.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddDriverInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");

        services.AddDbContext<DriverDbContext>(options =>
        {
            options.UseNpgsql(connectionString, npgsqlOptions =>
            {
                npgsqlOptions.MigrationsAssembly(typeof(DriverDbContext).Assembly.FullName);
                npgsqlOptions.EnableRetryOnFailure(maxRetryCount: 3);
            });
        });

        services.AddScoped<IDriverRepository, DriverRepository>();
        services.AddScoped<IOutboxStore, DriverOutboxStore>();

        return services;
    }
}
