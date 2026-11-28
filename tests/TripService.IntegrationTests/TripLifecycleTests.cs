using System.Net;
using System.Net.Http.Json;
using Fleet.TripService.Application.DTOs;
using FluentAssertions;

namespace TripService.IntegrationTests;

[Collection("TripApi")]
public class TripLifecycleTests
{
    private readonly TripApiFactory _factory;

    public TripLifecycleTests(TripApiFactory factory)
    {
        _factory = factory;
        _factory.ResetDefaultMocks();
    }

    [Fact]
    public async Task FullScheduledLifecycle_CreateAssignStartComplete_Succeeds()
    {
        var tenantId = Guid.NewGuid();
        var client = _factory.CreateTenantClient(tenantId);
        var start = DateTimeOffset.UtcNow.AddHours(1);

        var createResp = await client.PostAsJsonAsync("/api/v1/trips", new CreateTripRequest(
            new LocationDto(40.7128, -74.0060, "Depot"),
            new LocationDto(40.7580, -73.9855, "Midtown"),
            start,
            start.AddHours(2),
            "Van"));

        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await createResp.Content.ReadFromJsonAsync<TripResponse>();
        ArgumentNullException.ThrowIfNull(created);
        created.Status.Should().Be("Planned");
        created.TripType.Should().Be("Scheduled");

        var driverId = Guid.NewGuid();
        var vehicleId = Guid.NewGuid();

        var assignDriverResp = await client.PostAsJsonAsync(
            $"/api/v1/trips/{created.Id}/assign-driver", new AssignDriverRequest(driverId));
        assignDriverResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var assignVehicleResp = await client.PostAsJsonAsync(
            $"/api/v1/trips/{created.Id}/assign-vehicle", new AssignVehicleRequest(vehicleId));
        assignVehicleResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var assigned = await assignVehicleResp.Content.ReadFromJsonAsync<TripResponse>();
        ArgumentNullException.ThrowIfNull(assigned);
        assigned.Status.Should().Be("Assigned");

        var startResp = await client.PostAsync($"/api/v1/trips/{created.Id}/start", null);
        startResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var started = await startResp.Content.ReadFromJsonAsync<TripResponse>();
        ArgumentNullException.ThrowIfNull(started);
        started.Status.Should().Be("InProgress");
        started.ActualStart.Should().NotBeNull();

        // Complete without explicit distanceKm -> fetches 15.5m from IGpsServiceClient
        var completeResp = await client.PostAsJsonAsync($"/api/v1/trips/{created.Id}/complete", new CompleteTripRequest());
        completeResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var completed = await completeResp.Content.ReadFromJsonAsync<TripResponse>();
        ArgumentNullException.ThrowIfNull(completed);
        completed.Status.Should().Be("Completed");
        completed.ActualEnd.Should().NotBeNull();
        completed.DistanceKm.Should().Be(15.5m);
    }
}
