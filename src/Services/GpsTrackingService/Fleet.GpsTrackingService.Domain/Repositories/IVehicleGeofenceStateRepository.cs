using Fleet.GpsTrackingService.Domain.Entities;

namespace Fleet.GpsTrackingService.Domain.Repositories;

public interface IVehicleGeofenceStateRepository
{
    Task<IReadOnlyList<VehicleGeofenceState>> GetStatesAsync(Guid vehicleId, CancellationToken ct = default);
    Task UpsertAsync(Guid vehicleId, Guid geofenceId, bool isInside, DateTimeOffset timestamp, CancellationToken ct = default);
}
