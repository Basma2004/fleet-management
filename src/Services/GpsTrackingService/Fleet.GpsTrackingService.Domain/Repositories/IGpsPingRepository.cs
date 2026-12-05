using Fleet.GpsTrackingService.Domain.Entities;
using Fleet.GpsTrackingService.Domain.Models;
using Fleet.Shared.Domain;

namespace Fleet.GpsTrackingService.Domain.Repositories;

public interface IGpsPingRepository
{
    Task InsertAsync(GpsPing ping, CancellationToken ct = default);
    Task<bool> ExistsByMessageIdAsync(Guid messageId, CancellationToken ct = default);
    Task<IReadOnlyList<GpsPing>> GetTrackAsync(Guid vehicleId, Guid tenantId, DateTimeOffset from, DateTimeOffset to, PaginationParams pagination, CancellationToken ct = default);
    Task<int> GetTrackCountAsync(Guid vehicleId, Guid tenantId, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default);
    Task<DistanceCalculationResult> GetDistanceAsync(Guid vehicleId, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default);
}
