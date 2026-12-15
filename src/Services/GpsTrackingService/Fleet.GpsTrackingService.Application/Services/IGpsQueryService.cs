using Fleet.GpsTrackingService.Application.DTOs;
using Fleet.Shared.Domain;

namespace Fleet.GpsTrackingService.Application.Services;

public interface IGpsQueryService
{
    Task<Result<VehicleLocationResponse>> GetLatestLocationAsync(Guid vehicleId, CancellationToken ct = default);
    Task<Result<VehicleLocationResponse>> GetLatestLocationAsync(Guid vehicleId, Guid tenantId, CancellationToken ct = default);
    Task<Result<PagedResult<TrackPointResponse>>> GetTrackAsync(Guid vehicleId, Guid tenantId, DateTimeOffset from, DateTimeOffset to, PaginationParams pagination, CancellationToken ct = default);
    Task<Result<IReadOnlyList<NearbyVehicleResponse>>> GetNearbyVehiclesAsync(double lat, double lon, double radiusMeters, Guid tenantId, CancellationToken ct = default);
    Task<Result<VehicleDistanceResponse>> GetDistanceAsync(Guid vehicleId, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default);
}
