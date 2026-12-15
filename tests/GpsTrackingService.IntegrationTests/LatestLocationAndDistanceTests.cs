using System.Net;
using System.Net.Http.Json;
using Fleet.GpsTrackingService.Application.DTOs;
using FluentAssertions;

namespace GpsTrackingService.IntegrationTests;

[Collection("GpsApi")]
public class LatestLocationAndDistanceTests
{
    private readonly GpsApiFactory _factory;

    public LatestLocationAndDistanceTests(GpsApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task UnknownVehicleLocation_Returns404()
    {
        var client = _factory.CreateTenantClient(Guid.NewGuid());
        var response = await client.GetAsync($"/api/v1/vehicles/{Guid.NewGuid()}/location");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task InternalEndpoint_WithoutApiKey_Returns401()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync($"/api/internal/vehicles/{Guid.NewGuid()}/position");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task PublicLocationEndpoint_WithoutJwt_Returns401()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync($"/api/v1/vehicles/{Guid.NewGuid()}/location");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CrossTenantLocationQuery_Returns404()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var vehicleId = Guid.NewGuid();
        var clientA = _factory.CreateTenantClient(tenantA);
        var clientB = _factory.CreateTenantClient(tenantB);

        await _factory.PublishGpsPingAsync(tenantA, new GpsPingMessage(
            Guid.NewGuid(), vehicleId.ToString(), DateTimeOffset.UtcNow, 40.7100, -74.0060, 40f, 0f, true, 1000.0f));

        await GpsApiFactory.WaitUntilAsync(async () =>
        {
            var r = await clientA.GetAsync($"/api/v1/vehicles/{vehicleId}/location");
            return r.StatusCode == HttpStatusCode.OK;
        });

        var crossTenantResponse = await clientB.GetAsync($"/api/v1/vehicles/{vehicleId}/location");
        crossTenantResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ThreePingsWithOdometer_ReturnsLatestLocation_AndOdometerDistance()
    {
        var tenantId = Guid.NewGuid();
        var vehicleId = Guid.NewGuid();
        var client = _factory.CreateTenantClient(tenantId);
        var internalClient = _factory.CreateInternalClient();
        var start = DateTimeOffset.UtcNow.AddMinutes(-10);

        await _factory.PublishGpsPingAsync(tenantId, new GpsPingMessage(
            Guid.NewGuid(), vehicleId.ToString(), start, 40.7100, -74.0060, 40f, 0f, true, 1000.0f));
        await _factory.PublishGpsPingAsync(tenantId, new GpsPingMessage(
            Guid.NewGuid(), vehicleId.ToString(), start.AddMinutes(3), 40.7200, -74.0060, 45f, 0f, true, 1005.5f));
        await _factory.PublishGpsPingAsync(tenantId, new GpsPingMessage(
            Guid.NewGuid(), vehicleId.ToString(), start.AddMinutes(6), 40.7300, -74.0060, 50f, 0f, true, 1012.5f));

        await GpsApiFactory.WaitUntilAsync(async () =>
        {
            var r = await client.GetAsync($"/api/v1/vehicles/{vehicleId}/location");
            if (!r.IsSuccessStatusCode) return false;
            var loc = await r.Content.ReadFromJsonAsync<VehicleLocationResponse>();
            return loc is not null && Math.Abs(loc.Lat - 40.7300) < 0.0001;
        });

        var from = Uri.EscapeDataString(start.AddMinutes(-1).ToString("O"));
        var to = Uri.EscapeDataString(start.AddMinutes(10).ToString("O"));

        var dist = await internalClient.GetFromJsonAsync<VehicleDistanceResponse>(
            $"/api/internal/vehicles/{vehicleId}/distance?from={from}&to={to}");

        dist.Should().NotBeNull();
        dist!.Method.Should().Be("odometer");
        dist.DistanceKm.Should().Be(12.5m);
    }

    [Fact]
    public async Task PingsWithoutOdometer_FallsBackToPostGisDistance()
    {
        var tenantId = Guid.NewGuid();
        var vehicleId = Guid.NewGuid();
        var client = _factory.CreateTenantClient(tenantId);
        var internalClient = _factory.CreateInternalClient();
        var start = DateTimeOffset.UtcNow.AddMinutes(-5);

        // ~1.11 km north along longitude -74.0060 (0.01 deg latitude)
        await _factory.PublishGpsPingAsync(tenantId, new GpsPingMessage(
            Guid.NewGuid(), vehicleId.ToString(), start, 40.7100, -74.0060, 40f, 0f, true, null));
        await _factory.PublishGpsPingAsync(tenantId, new GpsPingMessage(
            Guid.NewGuid(), vehicleId.ToString(), start.AddMinutes(2), 40.7200, -74.0060, 40f, 0f, true, null));

        await GpsApiFactory.WaitUntilAsync(async () =>
        {
            var from = Uri.EscapeDataString(start.AddMinutes(-1).ToString("O"));
            var to = Uri.EscapeDataString(start.AddMinutes(5).ToString("O"));
            var dist = await internalClient.GetFromJsonAsync<VehicleDistanceResponse>(
                $"/api/internal/vehicles/{vehicleId}/distance?from={from}&to={to}");
            return dist is not null && dist.Method == "postgis" && dist.DistanceKm > 1.0m;
        });

        var finalFrom = Uri.EscapeDataString(start.AddMinutes(-1).ToString("O"));
        var finalTo = Uri.EscapeDataString(start.AddMinutes(5).ToString("O"));
        var result = await internalClient.GetFromJsonAsync<VehicleDistanceResponse>(
            $"/api/internal/vehicles/{vehicleId}/distance?from={finalFrom}&to={finalTo}");

        result!.Method.Should().Be("postgis");
        result.DistanceKm.Should().BeInRange(1.0m, 1.25m);
    }
}
