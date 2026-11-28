using System.Net.Http.Json;
using Fleet.Shared.Contracts.IntegrationEvents;
using Fleet.TripService.Application.DTOs;
using Fleet.TripService.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace TripService.IntegrationTests;

[Collection("TripApi")]
public class HybridLifecycleTests
{
    private readonly TripApiFactory _factory;

    public HybridLifecycleTests(TripApiFactory factory)
    {
        _factory = factory;
        _factory.ResetDefaultMocks();
    }

    [Fact]
    public async Task ScheduledTrip_AutoStarts_SurvivesMidRouteStop_AndCompletesOnArrival()
    {
        var tenantId = Guid.NewGuid();
        var driverId = Guid.NewGuid();
        var vehicleId = Guid.NewGuid();
        var client = _factory.CreateTenantClient(tenantId);
        var t0 = DateTimeOffset.UtcNow.AddMinutes(-30);

        // 1. Create & assign Scheduled trip
        var createResp = await client.PostAsJsonAsync("/api/v1/trips", new CreateTripRequest(
            new LocationDto(40.7100, -74.0060, "Start"),
            new LocationDto(40.7800, -73.9600, "Destination"),
            t0.AddMinutes(5),
            t0.AddHours(2)));
        var trip = await createResp.Content.ReadFromJsonAsync<TripResponse>();
        ArgumentNullException.ThrowIfNull(trip);

        await client.PostAsJsonAsync($"/api/v1/trips/{trip.Id}/assign-driver", new AssignDriverRequest(driverId));
        await client.PostAsJsonAsync($"/api/v1/trips/{trip.Id}/assign-vehicle", new AssignVehicleRequest(vehicleId));

        // 2. Vehicle moves within grace window -> Auto-starts Scheduled trip
        await _factory.PublishPositionUpdateAsync(new VehiclePositionUpdated(
            vehicleId, tenantId, 40.7120, -74.0050, 35.0, 45.0, true, 2000f, t0));

        await TripApiFactory.WaitUntilAsync(async () =>
        {
            var t = await client.GetFromJsonAsync<TripResponse>($"/api/v1/trips/{trip.Id}");
            return t is not null && t.Status == "InProgress";
        });

        // 3. Anti-split: stops mid-route (~4 km from destination) for 10 min -> must STAY InProgress
        await _factory.PublishPositionUpdateAsync(new VehiclePositionUpdated(
            vehicleId, tenantId, 40.7400, -73.9850, 0.0, 0.0, false, 2006f, t0.AddMinutes(8)));
        await TripApiFactory.WaitUntilAsync(async () =>
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<TripDbContext>();
            var entity = await db.Trips.AsNoTracking().FirstAsync(x => x.Id == trip.Id);
            return entity.StationarySince.HasValue;
        });

        await _factory.PublishPositionUpdateAsync(new VehiclePositionUpdated(
            vehicleId, tenantId, 40.7400, -73.9850, 0.0, 0.0, false, 2006f, t0.AddMinutes(18)));
        await Task.Delay(500);

        var midRoute = await client.GetFromJsonAsync<TripResponse>($"/api/v1/trips/{trip.Id}");
        ArgumentNullException.ThrowIfNull(midRoute);
        midRoute.Status.Should().Be("InProgress");

        // 4. Resumes moving -> resets StationarySince, then arrives at destination and stops 6 min with ignition OFF
        await _factory.PublishPositionUpdateAsync(new VehiclePositionUpdated(
            vehicleId, tenantId, 40.7795, -73.9602, 25.0, 45.0, true, 2015f, t0.AddMinutes(22)));
        await TripApiFactory.WaitUntilAsync(async () =>
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<TripDbContext>();
            var entity = await db.Trips.AsNoTracking().FirstAsync(x => x.Id == trip.Id);
            return !entity.StationarySince.HasValue;
        });

        await _factory.PublishPositionUpdateAsync(new VehiclePositionUpdated(
            vehicleId, tenantId, 40.7800, -73.9600, 0.0, 0.0, false, 2015.5f, t0.AddMinutes(23)));
        await TripApiFactory.WaitUntilAsync(async () =>
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<TripDbContext>();
            var entity = await db.Trips.AsNoTracking().FirstAsync(x => x.Id == trip.Id);
            return entity.StationarySince.HasValue;
        });

        await _factory.PublishPositionUpdateAsync(new VehiclePositionUpdated(
            vehicleId, tenantId, 40.7800, -73.9600, 0.0, 0.0, false, 2015.5f, t0.AddMinutes(29)));

        await TripApiFactory.WaitUntilAsync(async () =>
        {
            var t = await client.GetFromJsonAsync<TripResponse>($"/api/v1/trips/{trip.Id}");
            return t is not null && t.Status == "Completed";
        });

        var done = await client.GetFromJsonAsync<TripResponse>($"/api/v1/trips/{trip.Id}");
        ArgumentNullException.ThrowIfNull(done);
        done.Status.Should().Be("Completed");
        done.DistanceKm.Should().Be(15.5m);
    }
}
