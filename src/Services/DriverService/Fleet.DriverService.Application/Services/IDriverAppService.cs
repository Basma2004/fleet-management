using Fleet.DriverService.Application.DTOs;
using Fleet.DriverService.Domain.Models;
using Fleet.Shared.Domain;

namespace Fleet.DriverService.Application.Services;

public interface IDriverAppService
{
    Task<Result<DriverResponse>> CreateAsync(Guid tenantId, CreateDriverRequest request, string actorId, CancellationToken ct);
    Task<Result<DriverResponse>> GetByIdAsync(Guid id, Guid tenantId, CancellationToken ct);
    Task<Result<PagedResult<DriverResponse>>> GetAllAsync(Guid tenantId, DriverFilter filter, PaginationParams pagination, CancellationToken ct);
    Task<Result<DriverResponse>> UpdateAsync(Guid id, Guid tenantId, UpdateDriverRequest request, string actorId, CancellationToken ct);
    Task<Result> DeleteAsync(Guid id, Guid tenantId, string actorId, CancellationToken ct);
    Task<Result<DriverResponse>> ChangeStatusAsync(Guid id, Guid tenantId, ChangeDriverStatusRequest request, string actorId, CancellationToken ct);
    Task<Result<IReadOnlyList<AvailableDriverResponse>>> GetAvailableAsync(Guid tenantId, DateTimeOffset from, DateTimeOffset to, CancellationToken ct);
    Task<Result<DriverAvailabilityCheckResponse>> CheckAvailabilityAsync(Guid id, Guid tenantId, CancellationToken ct);
}
