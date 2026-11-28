using Fleet.GpsTrackingService.Application.DTOs;
using Fleet.Shared.Domain;

namespace Fleet.GpsTrackingService.Application.Services;

public interface IGpsPingProcessingService
{
    Task<Result> ProcessPingAsync(GpsPingMessage message, Guid tenantId, CancellationToken ct = default);
}
