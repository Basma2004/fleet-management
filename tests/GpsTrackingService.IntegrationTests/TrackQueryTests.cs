using System.Net;
using System.Net.Http.Json;
using Fleet.GpsTrackingService.Application.DTOs;
using Fleet.Shared.Domain;
using FluentAssertions;

namespace GpsTrackingService.IntegrationTests;

[Collection("GpsApi")]
public class TrackQueryTests
{
    private readonly GpsApiFactory _factory;

    public TrackQueryTests(GpsApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task TrackQuery_ReturnsOrderedPoints_AndEnforcesSevenDayLimit()
    {
        var tenantId = Guid.NewGuid();
        var vehicleId = Guid.NewGuid();
        var client = _factory.CreateTenantClient(tenantId);
        var start = DateTimeOffset.UtcNow.AddHours(-2);

        for (int i = 0; i < 5; i++)
        {
            await _factory.PublishGpsPingAsync(tenantId, new GpsPingMessage(
                Guid.NewGuid(),
                vehicleId.ToString(),
                start.AddMinutes(i * 10),
                40.70 + (i * 0.001),
                -74.00,
                30f,
                90f,
                true,
                null));
        }

        var from = Uri.EscapeDataString(start.AddMinutes(-5).ToString("O"));
        var to = Uri.EscapeDataString(start.AddHours(1).ToString("O"));

        await GpsApiFactory.WaitUntilAsync(async () =>
        {
            var res = await client.GetFromJsonAsync<PagedResult<TrackPointResponse>>(
                $"/api/v1/vehicles/{vehicleId}/track?from={from}&to={to}");
            return res is not null && res.TotalCount == 5;
        });

        var track = await client.GetFromJsonAsync<PagedResult<TrackPointResponse>>(
            $"/api/v1/vehicles/{vehicleId}/track?from={from}&to={to}");

        track!.Items.Should().HaveCount(5);
        track.Items.Should().BeInAscendingOrder(p => p.Time);

        // Query outside window -> empty
        var emptyFrom = Uri.EscapeDataString(start.AddDays(-3).ToString("O"));
        var emptyTo = Uri.EscapeDataString(start.AddDays(-2).ToString("O"));
        var emptyTrack = await client.GetFromJsonAsync<PagedResult<TrackPointResponse>>(
            $"/api/v1/vehicles/{vehicleId}/track?from={emptyFrom}&to={emptyTo}");
        emptyTrack!.Items.Should().BeEmpty();

        // Range > 7 days -> 400 Bad Request
        var badFrom = Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(-10).ToString("O"));
        var badTo = Uri.EscapeDataString(DateTimeOffset.UtcNow.ToString("O"));
        var badResp = await client.GetAsync($"/api/v1/vehicles/{vehicleId}/track?from={badFrom}&to={badTo}");
        badResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
