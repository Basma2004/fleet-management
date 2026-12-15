using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Fleet.Shared.Auth;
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
    private const string TestJwtIssuer = "https://test.fleet.local";
    private const string TestJwtAudience = "fleet-api";
    private const string TestJwtSigningKey = "Test-Only-Signing-Key-At-Least-32-Bytes-Long!";

    public Mock<IDriverServiceClient> DriverClientMock { get; } = new();
    public Mock<IVehicleServiceClient> VehicleClientMock { get; } = new();
    public Mock<IGpsServiceClient> GpsClientMock { get; } = new();

    private readonly PostgreSqlContainer _dbContainer = new PostgreSqlBuilder()
        .WithImage("timescale/timescaledb-ha:pg16-all")
        .WithDatabase("fleet_trip_test")
        .WithUsername("fleet")
        .WithPassword("test_ephemeral_pg_pwd")
        .Build();

    private readonly RabbitMqContainer _rabbitContainer = new RabbitMqBuilder()
        .WithImage("rabbitmq:3-management")
        .WithUsername("fleet")
        .WithPassword("test_ephemeral_rmq_pwd")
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
                ["RabbitMQ:Password"] = "test_ephemeral_rmq_pwd",
                ["InternalApi:ApiKey"] = "test-internal-api-key-123",
                ["Jwt:Issuer"] = TestJwtIssuer,
                ["Jwt:Audience"] = TestJwtAudience,
                ["Jwt:SigningKey"] = TestJwtSigningKey,
                ["RateLimiting:PermitLimitPerMinute"] = "10000",
                ["RateLimiting:WritePermitLimitPerMinute"] = "10000"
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
