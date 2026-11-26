using Fleet.GpsTrackingService.Application.DTOs;
using Fleet.Shared.Domain;

namespace Fleet.GpsTrackingService.Application.Services;

public interface IGeofenceService
{
    Task<Result<GeofenceResponse>> CreateAsync(Guid tenantId, CreateGeofenceRequest request, string actorId, CancellationToken ct = default);
    Task<Result<GeofenceResponse>> GetByIdAsync(Guid id, Guid tenantId, CancellationToken ct = default);
    Task<Result<IReadOnlyList<GeofenceResponse>>> GetActiveByTenantAsync(Guid tenantId, CancellationToken ct = default);
    Task<Result> DeactivateAsync(Guid id, Guid tenantId, string actorId, CancellationToken ct = default);
}
