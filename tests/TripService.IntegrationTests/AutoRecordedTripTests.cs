using System.Net.Http.Json;
using Fleet.Shared.Contracts.IntegrationEvents;
using Fleet.Shared.Domain;
using Fleet.TripService.Application.DTOs;
using Fleet.TripService.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace TripService.IntegrationTests;

[Collection("TripApi")]
public class AutoRecordedTripTests
{
    private readonly TripApiFactory _factory;

    public AutoRecordedTripTests(TripApiFactory factory)
    {
        _factory = factory;
        _factory.ResetDefaultMocks();
    }

    [Fact]
    public async Task MovementWithoutScheduledTrip_AutoCreatesUpdatesAndCompletesTrip()
    {
        var tenantId = Guid.NewGuid();
        var vehicleId = Guid.NewGuid();
        var client = _factory.CreateTenantClient(tenantId);
        var t0 = DateTimeOffset.UtcNow.AddMinutes(-30);

        // 1. Vehicle starts moving -> AutoRecorded trip created
        await _factory.PublishPositionUpdateAsync(new VehiclePositionUpdated(
            vehicleId, tenantId, 40.7100, -74.0060, 40.0, 90.0, true, 1000f, t0));

        Guid tripId = Guid.Empty;
        await TripApiFactory.WaitUntilAsync(async () =>
        {
            var paged = await client.GetFromJsonAsync<PagedResult<TripResponse>>(
                $"/api/v1/trips?tripType=AutoRecorded&vehicleId={vehicleId}");
            if (paged is null || paged.TotalCount == 0) return false;
            tripId = paged.Items[0].Id;
            return paged.Items[0].Status == "InProgress";
        });

        // 2. Vehicle continues moving -> Destination updates
        await _factory.PublishPositionUpdateAsync(new VehiclePositionUpdated(
            vehicleId, tenantId, 40.7600, -73.9800, 48.0, 45.0, true, 1015f, t0.AddMinutes(10)));

        await TripApiFactory.WaitUntilAsync(async () =>
        {
            var t = await client.GetFromJsonAsync<TripResponse>($"/api/v1/trips/{tripId}");
            return t is not null && Math.Abs(t.Destination.Lat - 40.7600) < 0.0001;
        });

        // 3. Vehicle stops with ignition OFF (sets StationarySince)
        await _factory.PublishPositionUpdateAsync(new VehiclePositionUpdated(
            vehicleId, tenantId, 40.7600, -73.9800, 0.0, 0.0, false, 1015.5f, t0.AddMinutes(12)));

        await TripApiFactory.WaitUntilAsync(async () =>
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<TripDbContext>();
            var entity = await db.Trips.AsNoTracking().FirstAsync(x => x.Id == tripId);
            return entity.StationarySince.HasValue;
        });

        // 4. Still stopped 16 minutes later (>= 15 min threshold) -> Auto-completed with distance!
        await _factory.PublishPositionUpdateAsync(new VehiclePositionUpdated(
            vehicleId, tenantId, 40.7600, -73.9800, 0.0, 0.0, false, 1015.5f, t0.AddMinutes(28)));

        await TripApiFactory.WaitUntilAsync(async () =>
        {
            var t = await client.GetFromJsonAsync<TripResponse>($"/api/v1/trips/{tripId}");
            return t is not null && t.Status == "Completed";
        });

        var completed = await client.GetFromJsonAsync<TripResponse>($"/api/v1/trips/{tripId}");
        ArgumentNullException.ThrowIfNull(completed);
        completed.TripType.Should().Be("AutoRecorded");
        completed.DistanceKm.Should().Be(15.5m);
        completed.Destination.Lat.Should().BeApproximately(40.7600, 0.0001);
    }
}
