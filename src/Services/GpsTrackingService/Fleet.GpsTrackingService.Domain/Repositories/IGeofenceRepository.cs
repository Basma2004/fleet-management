using Fleet.GpsTrackingService.Domain.Entities;

namespace Fleet.GpsTrackingService.Domain.Repositories;

public interface IGeofenceRepository
{
    Task<Geofence?> GetByIdAsync(Guid id, Guid tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<Geofence>> GetActiveByTenantAsync(Guid tenantId, CancellationToken ct = default);
    Task AddAsync(Geofence geofence, CancellationToken ct = default);
    Task UpdateAsync(Geofence geofence, CancellationToken ct = default);
    Task<IReadOnlyList<Geofence>> GetGeofencesContainingPointAsync(Guid tenantId, double lat, double lon, CancellationToken ct = default);
}
