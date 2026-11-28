using Fleet.FuelService.Application.Interfaces;
using Fleet.FuelService.Infrastructure;
using Fleet.FuelService.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;

namespace FuelService.IntegrationTests;

/// <summary>
/// Test factory that uses in-memory EF Core and a mock ML sidecar client.
/// </summary>
public class FuelApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string _dbName = $"fuel_integration_test_{Guid.NewGuid():N}";
    private readonly Mock<IMlSidecarClient> _mlSidecarMock = new();
    public Mock<IMlSidecarClient> MlSidecarMock => _mlSidecarMock;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            // Replace real DB with isolated in-memory database per test fixture
            services.RemoveAll<DbContextOptions<FuelDbContext>>();
            services.RemoveAll<FuelDbContext>();
            services.AddDbContext<FuelDbContext>(opts =>
                opts.UseInMemoryDatabase(_dbName));

            // Replace real ML sidecar with mock
            services.RemoveAll<IMlSidecarClient>();
            services.AddSingleton(_mlSidecarMock.Object);
        });

        builder.UseEnvironment("Test");
    }

    public async Task InitializeAsync()
    {
        // Seed the database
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
