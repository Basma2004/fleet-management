using Fleet.Shared.Contracts.IntegrationEvents;
using Fleet.TripService.Application.Clients;
using Fleet.TripService.Infrastructure.Persistence;
using MassTransit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace TripService.IntegrationTests;

public class TripApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public Mock<IDriverServiceClient> DriverClientMock { get; } = new();
    public Mock<IVehicleServiceClient> VehicleClientMock { get; } = new();
    public Mock<IGpsServiceClient> GpsClientMock { get; } = new();

    private readonly PostgreSqlContainer _dbContainer = new PostgreSqlBuilder()
        .WithImage("timescale/timescaledb-ha:pg16-all")
        .WithDatabase("fleet_trip_test")
        .WithUsername("fleet")
        .WithPassword("fleet_dev_pwd")
        .Build();

    private readonly RabbitMqContainer _rabbitContainer = new RabbitMqBuilder()
        .WithImage("rabbitmq:3-management")
        .WithUsername("fleet")
        .WithPassword("fleet_dev_pwd")
        .Build();

    public TripApiFactory()
    {
        ResetDefaultMocks();
    }

    public void ResetDefaultMocks()
    {
        DriverClientMock.Reset();
        VehicleClientMock.Reset();
        GpsClientMock.Reset();

        DriverClientMock
            .Setup(c => c.GetDriverAvailabilityAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DriverAvailabilityInfo(true, true, "Available"));

        VehicleClientMock
            .Setup(c => c.GetVehicleAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, Guid _, CancellationToken _) => new VehicleInfo(id, "Active", "Van", "DEV-01"));

        GpsClientMock
            .Setup(c => c.GetDistanceAsync(It.IsAny<Guid>(), It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(15.5m);
    }

    public async Task InitializeAsync()
    {
        await Task.WhenAll(
            _dbContainer.StartAsync(),
            _rabbitContainer.StartAsync());

        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<TripDbContext>();
        await dbContext.Database.MigrateAsync();
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _dbContainer.DisposeAsync();
        await _rabbitContainer.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = _dbContainer.GetConnectionString(),
                ["RabbitMQ:Host"] = _rabbitContainer.Hostname,
                ["RabbitMQ:Port"] = _rabbitContainer.GetMappedPublicPort(5672).ToString(),
                ["RabbitMQ:Username"] = "fleet",
                ["RabbitMQ:Password"] = "fleet_dev_pwd"
            });
        });

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDriverServiceClient>();
            services.RemoveAll<IVehicleServiceClient>();
            services.RemoveAll<IGpsServiceClient>();

            services.AddSingleton(DriverClientMock.Object);
            services.AddSingleton(VehicleClientMock.Object);
            services.AddSingleton(GpsClientMock.Object);
        });
    }

    public HttpClient CreateTenantClient(Guid tenantId)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Tenant-ID", tenantId.ToString());
        return client;
    }

    public async Task PublishPositionUpdateAsync(VehiclePositionUpdated message)
    {
        var bus = Services.GetRequiredService<IBus>();
        await bus.Publish(message);
    }

    public static async Task WaitUntilAsync(Func<Task<bool>> condition, int timeoutMs = 8000)
    {
        var deadline = DateTimeOffset.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (await condition())
                return;
            await Task.Delay(200);
        }

        throw new TimeoutException($"Condition was not satisfied within {timeoutMs}ms.");
    }
}

[CollectionDefinition("TripApi")]
public class TripApiCollection : ICollectionFixture<TripApiFactory>
{
}
