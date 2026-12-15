using Fleet.GpsTrackingService.Domain.Entities;
using Fleet.GpsTrackingService.Domain.Models;

namespace Fleet.GpsTrackingService.Domain.Repositories;

public interface IVehiclePositionRepository
{
    Task UpsertAsync(VehiclePosition position, CancellationToken ct = default);
    Task<VehiclePosition?> GetLatestAsync(Guid vehicleId, CancellationToken ct = default);
    Task<VehiclePosition?> GetLatestForTenantAsync(Guid vehicleId, Guid tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<NearbyVehicleResult>> GetNearbyAsync(double lat, double lon, double radiusMeters, Guid tenantId, CancellationToken ct = default);
}
