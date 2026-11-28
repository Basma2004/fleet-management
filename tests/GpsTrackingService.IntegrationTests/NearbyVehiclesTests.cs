using System.Net.Http.Json;
using Fleet.GpsTrackingService.Application.DTOs;
using FluentAssertions;

namespace GpsTrackingService.IntegrationTests;

[Collection("GpsApi")]
public class NearbyVehiclesTests
{
    private readonly GpsApiFactory _factory;

    public NearbyVehiclesTests(GpsApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task NearbyQuery_ReturnsOnlyVehiclesWithinRadius_SortedByDistance()
    {
        var tenantId = Guid.NewGuid();
        var client = _factory.CreateTenantClient(tenantId);
        var now = DateTimeOffset.UtcNow.AddSeconds(-5);

        var closestId = Guid.NewGuid();
        var mediumId = Guid.NewGuid();
        var farId = Guid.NewGuid();

        // Reference center: (40.7128, -74.0060)
        await _factory.PublishGpsPingAsync(tenantId, new GpsPingMessage(
            Guid.NewGuid(), closestId.ToString(), now, 40.7130, -74.0060, 20f, 0f, true, null)); // ~22 m
        await _factory.PublishGpsPingAsync(tenantId, new GpsPingMessage(
            Guid.NewGuid(), mediumId.ToString(), now, 40.7200, -74.0060, 20f, 0f, true, null));  // ~800 m
        await _factory.PublishGpsPingAsync(tenantId, new GpsPingMessage(
            Guid.NewGuid(), farId.ToString(), now, 41.0000, -74.0060, 20f, 0f, true, null));     // ~32 km

        await GpsApiFactory.WaitUntilAsync(async () =>
        {
            var r1 = await client.GetAsync($"/api/v1/vehicles/{closestId}/location");
            var r2 = await client.GetAsync($"/api/v1/vehicles/{mediumId}/location");
            var r3 = await client.GetAsync($"/api/v1/vehicles/{farId}/location");
            return r1.IsSuccessStatusCode && r2.IsSuccessStatusCode && r3.IsSuccessStatusCode;
        });

        var nearby = await client.GetFromJsonAsync<List<NearbyVehicleResponse>>(
            "/api/v1/vehicles/nearby?lat=40.7128&lon=-74.0060&radiusMeters=2000");

        nearby.Should().NotBeNull();
        ArgumentNullException.ThrowIfNull(nearby);
        nearby.Select(v => v.VehicleId).Should().ContainInOrder(closestId, mediumId);
        nearby.Select(v => v.VehicleId).Should().NotContain(farId);
        nearby[0].DistanceMeters.Should().BeLessThan(nearby[1].DistanceMeters);
    }
}
