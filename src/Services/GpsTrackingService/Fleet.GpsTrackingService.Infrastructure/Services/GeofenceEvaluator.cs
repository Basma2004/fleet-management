using Fleet.GpsTrackingService.Application.Services;
using Fleet.GpsTrackingService.Domain.Repositories;
using Fleet.Shared.Contracts.IntegrationEvents;
using Fleet.Shared.Messaging;
using Microsoft.Extensions.Logging;

namespace Fleet.GpsTrackingService.Infrastructure.Services;

public class GeofenceEvaluator : IGeofenceEvaluator
{
    private readonly IGeofenceRepository _geofenceRepository;
    private readonly IVehicleGeofenceStateRepository _stateRepository;
    private readonly IEventPublisher _eventPublisher;
    private readonly ILogger<GeofenceEvaluator> _logger;

    public GeofenceEvaluator(
        IGeofenceRepository geofenceRepository,
        IVehicleGeofenceStateRepository stateRepository,
        IEventPublisher eventPublisher,
        ILogger<GeofenceEvaluator> logger)
    {
        _geofenceRepository = geofenceRepository;
        _stateRepository = stateRepository;
        _eventPublisher = eventPublisher;
        _logger = logger;
    }

    public async Task EvaluateAsync(
        Guid vehicleId,
        Guid tenantId,
        double lat,
        double lon,
        DateTimeOffset timestamp,
        CancellationToken ct = default)
    {
        var activeGeofences = await _geofenceRepository.GetActiveByTenantAsync(tenantId, ct);
        if (activeGeofences.Count == 0)
            return;

        var containingGeofences = await _geofenceRepository
            .GetGeofencesContainingPointAsync(tenantId, lat, lon, ct);
        var containingIds = containingGeofences.Select(g => g.Id).ToHashSet();

        var previousStates = await _stateRepository.GetStatesAsync(vehicleId, ct);
        var previousMap = previousStates.ToDictionary(s => s.GeofenceId, s => s.IsInside);

        foreach (var geofence in activeGeofences)
        {
            var wasInside = previousMap.GetValueOrDefault(geofence.Id, false);
            var isNowInside = containingIds.Contains(geofence.Id);

            if (!wasInside && isNowInside)
            {
                if (_logger.IsEnabled(LogLevel.Information))
                    _logger.LogInformation("Vehicle {VehicleId} entered geofence {GeofenceId}", vehicleId, geofence.Id);

                await _eventPublisher.PublishAsync(
                    new GeofenceEntered(vehicleId, geofence.Id, tenantId, lat, lon, timestamp), ct);

                await _eventPublisher.PublishAsync(new AuditEvent(
                    EventId: Guid.NewGuid(),
                    ActorId: vehicleId.ToString(),
                    ActorType: "device",
                    Action: "geofence_entered",
                    ResourceType: "geofence",
                    ResourceId: geofence.Id.ToString(),
                    TenantId: tenantId,
                    Timestamp: timestamp,
                    CorrelationId: null,
                    Payload: new Dictionary<string, object?>
                    {
                        ["vehicleId"] = vehicleId,
                        ["lat"] = lat,
                        ["lon"] = lon
                    }), ct);
            }
            else if (wasInside && !isNowInside)
            {
                if (_logger.IsEnabled(LogLevel.Information))
                    _logger.LogInformation("Vehicle {VehicleId} exited geofence {GeofenceId}", vehicleId, geofence.Id);

                await _eventPublisher.PublishAsync(
                    new GeofenceExited(vehicleId, geofence.Id, tenantId, lat, lon, timestamp), ct);

                await _eventPublisher.PublishAsync(new AuditEvent(
                    EventId: Guid.NewGuid(),
                    ActorId: vehicleId.ToString(),
                    ActorType: "device",
                    Action: "geofence_exited",
                    ResourceType: "geofence",
                    ResourceId: geofence.Id.ToString(),
                    TenantId: tenantId,
                    Timestamp: timestamp,
                    CorrelationId: null,
                    Payload: new Dictionary<string, object?>
                    {
                        ["vehicleId"] = vehicleId,
                        ["lat"] = lat,
                        ["lon"] = lon
                    }), ct);
            }

            await _stateRepository.UpsertAsync(vehicleId, geofence.Id, isNowInside, timestamp, ct);
        }
    }
}
