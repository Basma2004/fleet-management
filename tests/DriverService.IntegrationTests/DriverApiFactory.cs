using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Fleet.DriverService.Infrastructure.Persistence;

namespace DriverService.IntegrationTests;

public class DriverApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string TestInternalApiKey = "test-internal-api-key-123";

    private readonly PostgreSqlContainer _dbContainer = new PostgreSqlBuilder()
        .WithImage("timescale/timescaledb-ha:pg16")
        .WithDatabase("fleet_driver_test")
        .WithUsername("fleet")
        .WithPassword("fleet_dev_pwd")
        .Build();

    private readonly RabbitMqContainer _rabbitContainer = new RabbitMqBuilder()
        .WithImage("rabbitmq:3-management")
        .WithUsername("fleet")
        .WithPassword("fleet_dev_pwd")
        .Build();

    public async Task InitializeAsync()
    {
        // 1. Start fresh PostgreSQL & RabbitMQ containers in Docker
        await _dbContainer.StartAsync();
        await _rabbitContainer.StartAsync();

        // 2. Apply EF Core migrations to the fresh test database
        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DriverDbContext>();
        await dbContext.Database.MigrateAsync();
    }

    public new async Task DisposeAsync()
    {
        await _dbContainer.DisposeAsync();
        await _rabbitContainer.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) =>
        {
            // Override config with the dynamic ports assigned by Testcontainers
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = _dbContainer.GetConnectionString(),
                ["RabbitMQ:Host"] = _rabbitContainer.Hostname,
                ["RabbitMQ:Port"] = _rabbitContainer.GetMappedPublicPort(5672).ToString(),
                ["RabbitMQ:Username"] = "fleet",
                ["RabbitMQ:Password"] = "fleet_dev_pwd",
                ["InternalApi:ApiKey"] = TestInternalApiKey
            });
        });
    }
}

[CollectionDefinition("DriverApi")]
public class DriverApiCollection : ICollectionFixture<DriverApiFactory>
{
}
