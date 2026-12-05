using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Fleet.GpsTrackingService.Application.DTOs;
using Fleet.GpsTrackingService.Infrastructure.Persistence;
using Fleet.Shared.Auth;
using Fleet.Shared.Messaging;
using MassTransit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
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
    private const string TestJwtIssuer = "https://test.fleet.local";
    private const string TestJwtAudience = "fleet-api";
    private const string TestJwtSigningKey = "Test-Only-Signing-Key-At-Least-32-Bytes-Long!";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly PostgreSqlContainer _dbContainer = new PostgreSqlBuilder()
        .WithImage("timescale/timescaledb-ha:pg16-all")
        .WithDatabase("fleet_gps_test")
        .WithUsername("fleet")
        .WithPassword("test_ephemeral_pg_pwd")
        .Build();

    private readonly RabbitMqContainer _rabbitContainer = new RabbitMqBuilder()
        .WithImage("rabbitmq:3-management")
        .WithUsername("fleet")
        .WithPassword("test_ephemeral_rmq_pwd")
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

        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<GpsDbContext>();
        await dbContext.Database.MigrateAsync();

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
                ["RabbitMQ:Password"] = "test_ephemeral_rmq_pwd",
                ["Mqtt:Host"] = _mosquittoContainer.Hostname,
                ["Mqtt:Port"] = _mosquittoContainer.GetMappedPublicPort(1883).ToString(),
                ["Mqtt:Enabled"] = "true",
                ["Mqtt:ReconnectDelaySeconds"] = "1",
                ["InternalApi:ApiKey"] = TestInternalApiKey,
                ["Jwt:Issuer"] = TestJwtIssuer,
                ["Jwt:Audience"] = TestJwtAudience,
                ["Jwt:SigningKey"] = TestJwtSigningKey,
                ["RateLimiting:PermitLimitPerMinute"] = "10000",
                ["RateLimiting:WritePermitLimitPerMinute"] = "10000"
            });
        });
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEventPublisher>();
            services.AddScoped<IEventPublisher>(sp =>
                new RecordingEventPublisher(sp.GetRequiredService<IPublishEndpoint>(), PublishedEvents));
        });
    }

    public HttpClient CreateTenantClient(
        Guid tenantId,
        string role = Roles.SystemAdmin,
        string userId = "test-user")
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateTestJwt(tenantId, role, userId));
        return client;
    }

    public HttpClient CreateInternalClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Internal-Api-Key", TestInternalApiKey);
        return client;
    }

    public static string CreateTestJwt(Guid tenantId, string role = Roles.SystemAdmin, string userId = "test-user")
    {
        var now = DateTimeOffset.UtcNow;
        var headerJson = JsonSerializer.Serialize(new { alg = "HS256", typ = "JWT" });
        var payloadJson = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["sub"] = userId,
            ["tenant_id"] = tenantId.ToString(),
            ["role"] = role,
            ["iss"] = TestJwtIssuer,
            ["aud"] = TestJwtAudience,
            ["iat"] = now.ToUnixTimeSeconds(),
            ["exp"] = now.AddHours(1).ToUnixTimeSeconds()
        });

        var header = Base64UrlEncode(Encoding.UTF8.GetBytes(headerJson));
        var payload = Base64UrlEncode(Encoding.UTF8.GetBytes(payloadJson));
        var signingInput = $"{header}.{payload}";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(TestJwtSigningKey));
        var signature = Base64UrlEncode(hmac.ComputeHash(Encoding.ASCII.GetBytes(signingInput)));
        return $"{signingInput}.{signature}";
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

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
