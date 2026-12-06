using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Fleet.DriverService.Infrastructure.Persistence;
using Fleet.Shared.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace DriverService.IntegrationTests;

public class DriverApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string TestInternalApiKey = "test-internal-api-key-123";
    private const string TestJwtIssuer = "https://test.fleet.local";
    private const string TestJwtAudience = "fleet-api";
    private const string TestJwtSigningKey = "Test-Only-Signing-Key-At-Least-32-Bytes-Long!";

    private readonly PostgreSqlContainer _dbContainer = new PostgreSqlBuilder()
        .WithImage("timescale/timescaledb-ha:pg16")
        .WithDatabase("fleet_driver_test")
        .WithUsername("fleet")
        .WithPassword("test_ephemeral_pg_pwd")
        .Build();

    private readonly RabbitMqContainer _rabbitContainer = new RabbitMqBuilder()
        .WithImage("rabbitmq:3-management")
        .WithUsername("fleet")
        .WithPassword("test_ephemeral_rmq_pwd")
        .Build();

    public async Task InitializeAsync()
    {
        await _dbContainer.StartAsync();
        await _rabbitContainer.StartAsync();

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
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = _dbContainer.GetConnectionString(),
                ["RabbitMQ:Host"] = _rabbitContainer.Hostname,
                ["RabbitMQ:Port"] = _rabbitContainer.GetMappedPublicPort(5672).ToString(),
                ["RabbitMQ:Username"] = "fleet",
                ["RabbitMQ:Password"] = "test_ephemeral_rmq_pwd",
                ["InternalApi:ApiKey"] = TestInternalApiKey,
                ["Jwt:Issuer"] = TestJwtIssuer,
                ["Jwt:Audience"] = TestJwtAudience,
                ["Jwt:SigningKey"] = TestJwtSigningKey,
                ["RateLimiting:PermitLimitPerMinute"] = "10000",
                ["RateLimiting:WritePermitLimitPerMinute"] = "10000"
            });
        });
    }

    public HttpClient CreateAuthenticatedClient(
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
}

[CollectionDefinition("DriverApi")]
public class DriverApiCollection : ICollectionFixture<DriverApiFactory>
{
}
