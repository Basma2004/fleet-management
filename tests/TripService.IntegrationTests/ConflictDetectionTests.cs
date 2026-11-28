using System.Net;
using System.Net.Http.Json;
using Fleet.TripService.Application.DTOs;
using FluentAssertions;

namespace TripService.IntegrationTests;

[Collection("TripApi")]
public class ConflictDetectionTests
{
    private readonly TripApiFactory _factory;

    public ConflictDetectionTests(TripApiFactory factory)
    {
        _factory = factory;
        _factory.ResetDefaultMocks();
    }

    [Fact]
    public async Task OverlappingDriverAssignment_Returns409_AndConflictsEndpointReturnsOverlap()
    {
        var tenantId = Guid.NewGuid();
        var driverId = Guid.NewGuid();
        var client = _factory.CreateTenantClient(tenantId);
        var start = DateTimeOffset.UtcNow.AddHours(3);

        var t1Resp = await client.PostAsJsonAsync("/api/v1/trips", new CreateTripRequest(
            new LocationDto(40.71, -74.00), new LocationDto(40.75, -73.98), start, start.AddHours(2)));
        var trip1 = await t1Resp.Content.ReadFromJsonAsync<TripResponse>();
        ArgumentNullException.ThrowIfNull(trip1);

        var t2Resp = await client.PostAsJsonAsync("/api/v1/trips", new CreateTripRequest(
            new LocationDto(40.71, -74.00), new LocationDto(40.75, -73.98), start.AddHours(1), start.AddHours(3)));
        var trip2 = await t2Resp.Content.ReadFromJsonAsync<TripResponse>();
        ArgumentNullException.ThrowIfNull(trip2);

        (await client.PostAsJsonAsync($"/api/v1/trips/{trip1.Id}/assign-driver", new AssignDriverRequest(driverId)))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        // Assigning the same driver to overlapping Trip 2 must return 409 Conflict
        var conflictResp = await client.PostAsJsonAsync($"/api/v1/trips/{trip2.Id}/assign-driver", new AssignDriverRequest(driverId));
        conflictResp.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // GET /conflicts must report Trip 1
        var from = Uri.EscapeDataString(start.AddMinutes(30).ToString("O"));
        var to = Uri.EscapeDataString(start.AddHours(2).ToString("O"));
        var conflicts = await client.GetFromJsonAsync<List<TripConflictResponse>>(
            $"/api/v1/trips/conflicts?driverId={driverId}&from={from}&to={to}");

        ArgumentNullException.ThrowIfNull(conflicts);
        conflicts.Should().ContainSingle(c => c.TripId == trip1.Id);
    }
}
