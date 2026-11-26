using System.Net;
using System.Net.Http.Json;
using Fleet.GpsTrackingService.Application.DTOs;
using Fleet.Shared.Domain;
using FluentAssertions;

namespace GpsTrackingService.IntegrationTests;

[Collection("GpsApi")]
public class MqttIngestionTests
{
    private readonly GpsApiFactory _factory;

    public MqttIngestionTests(GpsApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task PublishMqttPing_AndDuplicate_PersistsExactlyOneRow()
    {
        var tenantId = Guid.NewGuid();
        var vehicleId = Guid.NewGuid();
        var client = _factory.CreateTenantClient(tenantId);
        var ts = DateTimeOffset.UtcNow.AddSeconds(-10);

        var ping = new GpsPingMessage(
            MessageId: Guid.NewGuid(),
            VehicleId: vehicleId.ToString(),
            Timestamp: ts,
            Lat: 40.7128,
            Lon: -74.0060,
            SpeedKph: 52.5f,
            Heading: 180f,
            Ignition: true,
            OdometerKm: 10000f);

        // Publish the exact same message twice (simulating QoS 1 redelivery)
        await _factory.PublishGpsPingAsync(tenantId, ping);
        await _factory.PublishGpsPingAsync(tenantId, ping);

        await GpsApiFactory.WaitUntilAsync(async () =>
        {
            var resp = await client.GetAsync($"/api/v1/vehicles/{vehicleId}/location");
            return resp.StatusCode == HttpStatusCode.OK;
        });

        // Give duplicate message a moment to be processed if still in flight
        await Task.Delay(500);

        var from = Uri.EscapeDataString(ts.AddMinutes(-1).ToString("O"));
        var to = Uri.EscapeDataString(ts.AddMinutes(1).ToString("O"));
        var trackResp = await client.GetFromJsonAsync<PagedResult<TrackPointResponse>>(
            $"/api/v1/vehicles/{vehicleId}/track?from={from}&to={to}");

        trackResp.Should().NotBeNull();
        trackResp!.TotalCount.Should().Be(1);
        trackResp.Items[0].Lat.Should().BeApproximately(40.7128, 0.0001);
    }
}
