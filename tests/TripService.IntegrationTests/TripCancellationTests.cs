using System.Net;
using System.Net.Http.Json;
using Fleet.TripService.Application.DTOs;
using FluentAssertions;

namespace TripService.IntegrationTests;

[Collection("TripApi")]
public class TripCancellationTests
{
    private readonly TripApiFactory _factory;

    public TripCancellationTests(TripApiFactory factory)
    {
        _factory = factory;
        _factory.ResetDefaultMocks();
    }

    [Fact]
    public async Task CancelPlanned_Succeeds_AndCancelCompleted_Returns400()
    {
        var tenantId = Guid.NewGuid();
        var client = _factory.CreateTenantClient(tenantId);
        var start = DateTimeOffset.UtcNow.AddHours(2);

        // 1. Cancel Planned trip -> 200 OK
        var plannedResp = await client.PostAsJsonAsync("/api/v1/trips", new CreateTripRequest(
            new LocationDto(40.71, -74.00), new LocationDto(40.75, -73.98), start, start.AddHours(1)));
        var planned = await plannedResp.Content.ReadFromJsonAsync<TripResponse>();
        ArgumentNullException.ThrowIfNull(planned);

        var cancelPlanned = await client.PostAsJsonAsync(
            $"/api/v1/trips/{planned.Id}/cancel", new CancelTripRequest("Customer rescheduled"));
        cancelPlanned.StatusCode.Should().Be(HttpStatusCode.OK);
        var cancelled = await cancelPlanned.Content.ReadFromJsonAsync<TripResponse>();
        ArgumentNullException.ThrowIfNull(cancelled);
        cancelled.Status.Should().Be("Cancelled");

        // 2. Complete a trip, then try to cancel -> 400 BadRequest
        var compResp = await client.PostAsJsonAsync("/api/v1/trips", new CreateTripRequest(
            new LocationDto(40.71, -74.00), new LocationDto(40.75, -73.98), start, start.AddHours(1)));
        var trip = await compResp.Content.ReadFromJsonAsync<TripResponse>();
        ArgumentNullException.ThrowIfNull(trip);

        await client.PostAsJsonAsync($"/api/v1/trips/{trip.Id}/assign-driver", new AssignDriverRequest(Guid.NewGuid()));
        await client.PostAsJsonAsync($"/api/v1/trips/{trip.Id}/assign-vehicle", new AssignVehicleRequest(Guid.NewGuid()));
        await client.PostAsync($"/api/v1/trips/{trip.Id}/start", null);
        await client.PostAsJsonAsync($"/api/v1/trips/{trip.Id}/complete", new CompleteTripRequest(10m));

        var cancelCompleted = await client.PostAsJsonAsync(
            $"/api/v1/trips/{trip.Id}/cancel", new CancelTripRequest("Too late"));
        cancelCompleted.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
