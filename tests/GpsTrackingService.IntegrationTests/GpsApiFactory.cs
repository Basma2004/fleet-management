using System.Collections.Concurrent;
using Fleet.Shared.Messaging;
using MassTransit;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Fleet.GpsTrackingService.Application.DTOs;
using Fleet.GpsTrackingService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MQTTnet;
using MQTTnet.Client;
using MQTTnet.Protocol;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace GpsTrackingService.IntegrationTests;

public class GpsApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public ConcurrentBag<object> PublishedEvents { get; } = [];
    public const string TestInternalApiKey = "test-internal-api-key-123";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly PostgreSqlContainer _dbContainer = new PostgreSqlBuilder()
        .WithImage("timescale/timescaledb-ha:pg16-all")
        .WithDatabase("fleet_gps_test")
        .WithUsername("fleet")
        .WithPassword("fleet_dev_pwd")
        .Build();

    private readonly RabbitMqContainer _rabbitContainer = new RabbitMqBuilder()
        .WithImage("rabbitmq:3-management")
        .WithUsername("fleet")
        .WithPassword("fleet_dev_pwd")
        .Build();

    private readonly IContainer _mosquittoContainer = new ContainerBuilder()
        .WithImage("eclipse-mosquitto:2")
        .WithPortBinding(1883, true)
        .WithCommand("sh", "-c", "printf 'listener 1883\nallow_anonymous true\n' > /tmp/m.conf && exec mosquitto -c /tmp/m.conf")
        .WithWaitStrategy(Wait.ForUnixContainer().UntilPortIsAvailable(1883))
        .Build();

    public async Task InitializeAsync()
    {
        await Task.WhenAll(
            _dbContainer.StartAsync(),
            _rabbitContainer.StartAsync(),
            _mosquittoContainer.StartAsync());

        // Boot host & ensure all EF Core + TimescaleDB migrations are applied
        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<GpsDbContext>();
        await dbContext.Database.MigrateAsync();

        // Give MqttSubscriberService a brief moment to connect and subscribe
        await Task.Delay(1500);
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _mosquittoContainer.DisposeAsync();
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
                ["RabbitMQ:Password"] = "fleet_dev_pwd",
                ["Mqtt:Host"] = _mosquittoContainer.Hostname,
                ["Mqtt:Port"] = _mosquittoContainer.GetMappedPublicPort(1883).ToString(),
                ["Mqtt:Enabled"] = "true",
                ["Mqtt:ReconnectDelaySeconds"] = "1",
                ["InternalApi:ApiKey"] = TestInternalApiKey
            });
        });
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEventPublisher>();
            services.AddScoped<IEventPublisher>(sp =>
                new RecordingEventPublisher(sp.GetRequiredService<IPublishEndpoint>(), PublishedEvents));
        });
    }

    public HttpClient CreateTenantClient(Guid tenantId)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Tenant-ID", tenantId.ToString());
        return client;
    }

    public HttpClient CreateInternalClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Internal-Api-Key", TestInternalApiKey);
        return client;
    }

    public async Task PublishGpsPingAsync(Guid tenantId, GpsPingMessage ping)
    {
        var factory = new MqttFactory();
        using var client = factory.CreateMqttClient();

        var options = new MqttClientOptionsBuilder()
            .WithTcpServer(_mosquittoContainer.Hostname, _mosquittoContainer.GetMappedPublicPort(1883))
            .WithClientId($"test-pub-{Guid.NewGuid():N}")
            .Build();

        await client.ConnectAsync(options);

        var payload = JsonSerializer.Serialize(ping, JsonOptions);
        var message = new MqttApplicationMessageBuilder()
            .WithTopic($"fleet/{tenantId}/vehicle/{ping.VehicleId}/gps")
            .WithPayload(payload)
            .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
            .Build();

        await client.PublishAsync(message);
        await client.DisconnectAsync();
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
internal sealed class RecordingEventPublisher : IEventPublisher
{
    private readonly EventPublisher _inner;
    private readonly ConcurrentBag<object> _recorded;

    public RecordingEventPublisher(IPublishEndpoint publishEndpoint, ConcurrentBag<object> recorded)
    {
        _inner = new EventPublisher(publishEndpoint);
        _recorded = recorded;
    }

    public async Task PublishAsync<T>(T @event, CancellationToken ct = default) where T : class
    {
        await _inner.PublishAsync(@event, ct);
        _recorded.Add(@event);
    }
}
[CollectionDefinition("GpsApi")]
public class GpsApiCollection : ICollectionFixture<GpsApiFactory>
{
}
