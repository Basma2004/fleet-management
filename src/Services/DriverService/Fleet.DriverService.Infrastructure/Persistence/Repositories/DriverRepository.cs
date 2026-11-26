using Dapper;
using Microsoft.EntityFrameworkCore;
using Fleet.DriverService.Domain.Entities;
using Fleet.DriverService.Domain.Models;
using Fleet.DriverService.Domain.Repositories;
using Fleet.Shared.Domain;

namespace Fleet.DriverService.Infrastructure.Persistence.Repositories;

public class DriverRepository : IDriverRepository
{
    private readonly DriverDbContext _context;

    public DriverRepository(DriverDbContext context)
    {
        _context = context;
    }

    public async Task<Driver?> GetByIdAsync(Guid id, Guid tenantId, CancellationToken ct)
    {
        return await _context.Drivers
            .FirstOrDefaultAsync(d => d.Id == id && d.TenantId == tenantId, ct);
    }

    public async Task<PagedResult<Driver>> GetAllAsync(
        Guid tenantId,
        DriverFilter filter,
        PaginationParams pagination,
        CancellationToken ct)
    {
        var connection = _context.Database.GetDbConnection();

        var statusStr = filter.Status?.ToString();
        var fullNamePattern = string.IsNullOrWhiteSpace(filter.FullName)
            ? null
            : $"%{filter.FullName.Trim()}%";
        var offset = (pagination.Page - 1) * pagination.PageSize;

        const string countSql = @"
            SELECT COUNT(*)
            FROM drivers
            WHERE tenant_id = @TenantId
              AND is_active = TRUE
              AND (@Status IS NULL OR status = @Status)
              AND (@FullNamePattern IS NULL OR full_name ILIKE @FullNamePattern);";

        const string querySql = @"
            SELECT id
            FROM drivers
            WHERE tenant_id = @TenantId
              AND is_active = TRUE
              AND (@Status IS NULL OR status = @Status)
              AND (@FullNamePattern IS NULL OR full_name ILIKE @FullNamePattern)
            ORDER BY created_at DESC
            OFFSET @Offset LIMIT @PageSize;";

        var parameters = new
        {
            TenantId = tenantId,
            Status = statusStr,
            FullNamePattern = fullNamePattern,
            Offset = offset,
            PageSize = pagination.PageSize
        };

        var totalCount = await connection.ExecuteScalarAsync<int>(countSql, parameters);
        var ids = (await connection.QueryAsync<Guid>(querySql, parameters)).ToList();

        if (ids.Count == 0)
        {
            return new PagedResult<Driver>(new List<Driver>(), totalCount, pagination.Page, pagination.PageSize);
        }

        var items = await _context.Drivers
            .AsNoTracking()
            .Where(d => ids.Contains(d.Id))
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync(ct);

        return new PagedResult<Driver>(items, totalCount, pagination.Page, pagination.PageSize);
    }

    public async Task AddAsync(Driver driver, CancellationToken ct)
    {
        await _context.Drivers.AddAsync(driver, ct);
        await _context.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Driver driver, CancellationToken ct)
    {
        var entry = _context.Entry(driver);
        if (entry.State == EntityState.Detached)
        {
            _context.Drivers.Update(driver);
        }

        await _context.SaveChangesAsync(ct);
    }

    public async Task<bool> IsLicenseUniqueAsync(
        string licenseNumber,
        Guid tenantId,
        Guid? excludeId,
        CancellationToken ct)
    {
        var normalizedLicense = licenseNumber.Trim().ToUpperInvariant();
        return !await _context.Drivers.AnyAsync(
            d => d.TenantId == tenantId
                 && d.LicenseNumber == normalizedLicense
                 && (!excludeId.HasValue || d.Id != excludeId.Value),
            ct);
    }

    public async Task<IReadOnlyList<Driver>> GetAvailableDriversAsync(
        Guid tenantId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken ct)
    {
        // Note: `from` and `to` are accepted for Phase 5 trip-overlap integration.
        // For MVP, availability filters on active status + Available + non-expired license.
        _ = from;
        _ = to;

        var connection = _context.Database.GetDbConnection();

        const string sql = @"
            SELECT id
            FROM drivers
            WHERE tenant_id = @TenantId
              AND is_active = TRUE
              AND status = 'Available'
              AND license_expiry >= @Today::date
            ORDER BY full_name;";

        // Pass UTC DateTime (not DateOnly) to avoid Dapper's missing built-in DateOnly parameter handler
        var parameters = new
        {
            TenantId = tenantId,
            Today = DateTime.UtcNow.Date
        };

        var ids = (await connection.QueryAsync<Guid>(sql, parameters)).ToList();
        if (ids.Count == 0)
        {
            return Array.Empty<Driver>();
        }

        return await _context.Drivers
            .AsNoTracking()
            .Where(d => ids.Contains(d.Id))
            .OrderBy(d => d.FullName)
            .ToListAsync(ct);
    }
}
