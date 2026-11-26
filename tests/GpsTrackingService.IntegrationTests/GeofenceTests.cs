using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fleet.GpsTrackingService.Application.DTOs;
using Fleet.GpsTrackingService.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Fleet.Shared.Contracts.IntegrationEvents;
namespace GpsTrackingService.IntegrationTests;

[Collection("GpsApi")]
public class GeofenceTests
{
    private readonly GpsApiFactory _factory;

    public GeofenceTests(GpsApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task CreateGeofence_EnterAndExitViaMqtt_UpdatesStateAndEmitsOutboxEvents()
    {
        var tenantId = Guid.NewGuid();
        var vehicleId = Guid.NewGuid();
        var client = _factory.CreateTenantClient(tenantId);

        using var geoDoc = JsonDocument.Parse("""
            {
              "type": "Polygon",
              "coordinates": [[
                [-74.02, 40.70],
                [-74.00, 40.70],
                [-74.00, 40.72],
                [-74.02, 40.72],
                [-74.02, 40.70]
              ]]
            }
            """);

        var createReq = new CreateGeofenceRequest("Manhattan Depot", geoDoc.RootElement);
        var createResp = await client.PostAsJsonAsync("/api/v1/geofences", createReq);
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);

        var geofence = await createResp.Content.ReadFromJsonAsync<GeofenceResponse>();
        geofence.Should().NotBeNull();
        geofence!.Active.Should().BeTrue();

        var t1 = DateTimeOffset.UtcNow.AddSeconds(-20);

        // 1. Ping INSIDE geofence -> GeofenceEntered
        await _factory.PublishGpsPingAsync(tenantId, new GpsPingMessage(
            Guid.NewGuid(), vehicleId.ToString(), t1, 40.71, -74.01, 25f, 90f, true, null));

        await GpsApiFactory.WaitUntilAsync(async () =>
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<GpsDbContext>();
            var state = await db.VehicleGeofenceStates
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.VehicleId == vehicleId && s.GeofenceId == geofence.Id);
            return state is not null && state.IsInside;
        });

        // 2. Ping OUTSIDE geofence -> GeofenceExited
        await _factory.PublishGpsPingAsync(tenantId, new GpsPingMessage(
            Guid.NewGuid(), vehicleId.ToString(), t1.AddSeconds(10), 40.80, -74.01, 55f, 0f, true, null));

        await GpsApiFactory.WaitUntilAsync(async () =>
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<GpsDbContext>();
            var state = await db.VehicleGeofenceStates
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.VehicleId == vehicleId && s.GeofenceId == geofence.Id);
            return state is not null && !state.IsInside;
        });

        // Verify both GeofenceEntered and GeofenceExited were published to RabbitMQ
        _factory.PublishedEvents.OfType<GeofenceEntered>()
            .Should().Contain(e => e.VehicleId == vehicleId && e.GeofenceId == geofence.Id && e.TenantId == tenantId);

        _factory.PublishedEvents.OfType<GeofenceExited>()
            .Should().Contain(e => e.VehicleId == vehicleId && e.GeofenceId == geofence.Id && e.TenantId == tenantId);

        // 3. Deactivate geofence
        var deleteResp = await client.DeleteAsync($"/api/v1/geofences/{geofence.Id}");
        deleteResp.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }
}
