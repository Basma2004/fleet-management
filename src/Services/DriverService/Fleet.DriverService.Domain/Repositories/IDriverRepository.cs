using Fleet.DriverService.Domain.Entities;
using Fleet.DriverService.Domain.Models;
using Fleet.Shared.Domain;

namespace Fleet.DriverService.Domain.Repositories;

/// <summary>
/// Domain persistence contract for drivers.
/// Implemented in Infrastructure using EF Core (writes/reads) and Dapper (availability queries).
/// </summary>
public interface IDriverRepository
{
    Task<Driver?> GetByIdAsync(Guid id, Guid tenantId, CancellationToken ct);
    Task<PagedResult<Driver>> GetAllAsync(Guid tenantId, DriverFilter filter, PaginationParams pagination, CancellationToken ct);
    Task AddAsync(Driver driver, CancellationToken ct);
    Task UpdateAsync(Driver driver, CancellationToken ct);
    Task<bool> IsLicenseUniqueAsync(string licenseNumber, Guid tenantId, Guid? excludeId, CancellationToken ct);
    Task<IReadOnlyList<Driver>> GetAvailableDriversAsync(Guid tenantId, DateTimeOffset from, DateTimeOffset to, CancellationToken ct);
}
