using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Fleet.FuelService.Application.Interfaces;
using Fleet.FuelService.Infrastructure.Persistence;
using Fleet.Shared.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;

namespace FuelService.IntegrationTests;

/// <summary>
/// Test factory that uses in-memory EF Core, a mock ML sidecar client, and real HS256 JWT auth.
/// </summary>
public class FuelApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string TestJwtIssuer = "https://test.fleet.local";
    private const string TestJwtAudience = "fleet-api";
    private const string TestJwtSigningKey = "Test-Only-Signing-Key-At-Least-32-Bytes-Long!";

    private readonly string _dbName = $"fuel_integration_test_{Guid.NewGuid():N}";
    private readonly Mock<IMlSidecarClient> _mlSidecarMock = new();
    public Mock<IMlSidecarClient> MlSidecarMock => _mlSidecarMock;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = TestJwtIssuer,
                ["Jwt:Audience"] = TestJwtAudience,
                ["Jwt:SigningKey"] = TestJwtSigningKey,
                ["InternalApi:ApiKey"] = "test-internal-api-key-123",
                ["RateLimiting:PermitLimitPerMinute"] = "10000",
                ["RateLimiting:WritePermitLimitPerMinute"] = "10000"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<FuelDbContext>>();
            services.RemoveAll<FuelDbContext>();
            services.AddDbContext<FuelDbContext>(opts =>
                opts.UseInMemoryDatabase(_dbName));

            services.RemoveAll<IMlSidecarClient>();
            services.AddSingleton(_mlSidecarMock.Object);
        });

        builder.UseEnvironment("Test");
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

    public async Task InitializeAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FuelDbContext>();
        await db.Database.EnsureCreatedAsync();
    }

    public new async Task DisposeAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FuelDbContext>();
        await db.Database.EnsureDeletedAsync();
        await base.DisposeAsync();
    }
}
