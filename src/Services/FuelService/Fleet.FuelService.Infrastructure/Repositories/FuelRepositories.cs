using Fleet.FuelService.Domain.Entities;
using Fleet.FuelService.Domain.Enums;
using Fleet.FuelService.Domain.Repositories;
using Fleet.FuelService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fleet.FuelService.Infrastructure.Repositories;

public sealed class ObdReadingRepository : IObdReadingRepository
{
    private const int MaxPageSize = 200;
    private readonly FuelDbContext _db;
    public ObdReadingRepository(FuelDbContext db) => _db = db;

    public async Task<ObdReading?> GetByIdAsync(int readingId, CancellationToken ct = default)
        => await _db.ObdReadings.FindAsync([readingId], ct);

    public async Task AddAsync(ObdReading reading, CancellationToken ct = default)
    {
        await _db.ObdReadings.AddAsync(reading, ct);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<bool> ExistsAsync(int readingId, CancellationToken ct = default)
        => await _db.ObdReadings.AnyAsync(r => r.ReadingId == readingId, ct);

    public async Task<IReadOnlyList<ObdReading>> GetByVehicleAsync(Guid tenantVehicleId, int page, int pageSize, CancellationToken ct = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        return await _db.ObdReadings
            .Where(r => r.TenantVehicleId == tenantVehicleId)
            .OrderByDescending(r => r.Ts)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .ToListAsync(ct);
    }
}

public sealed class FuelAlertRepository : IFuelAlertRepository
{
    private const int MaxPageSize = 200;
    private readonly FuelDbContext _db;
    public FuelAlertRepository(FuelDbContext db) => _db = db;

    public async Task<FuelAlert?> GetByIdAsync(int alertId, CancellationToken ct = default)
        => await _db.FuelAlerts.FindAsync([alertId], ct);

    public async Task<FuelAlert?> GetByIdForTenantAsync(int alertId, Guid tenantId, CancellationToken ct = default)
        => await _db.FuelAlerts.FirstOrDefaultAsync(a => a.AlertId == alertId && a.TenantId == tenantId, ct);

    public async Task AddAsync(FuelAlert alert, CancellationToken ct = default)
        => await _db.FuelAlerts.AddAsync(alert, ct);

    public async Task<IReadOnlyList<FuelAlert>> GetByVehicleAsync(Guid tenantVehicleId, Guid tenantId, int page, int pageSize, CancellationToken ct = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        return await _db.FuelAlerts
            .Where(a => a.TenantVehicleId == tenantVehicleId && a.TenantId == tenantId)
            .OrderByDescending(a => a.DetectedAt)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<FuelAlert>> GetByTenantAsync(Guid tenantId, int page, int pageSize, CancellationToken ct = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        return await _db.FuelAlerts
            .Where(a => a.TenantId == tenantId)
            .OrderByDescending(a => a.DetectedAt)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .ToListAsync(ct);
    }

    public async Task<FuelAlert?> GetLatestCooldownAlertAsync(Guid tenantVehicleId, string alertType, string modelVersion, DateTimeOffset since, CancellationToken ct = default)
    {
        // The cooldown is per vehicle + alert type + model: an unrelated alert type must not suppress this one.
        var query = _db.FuelAlerts.Where(a => a.TenantVehicleId == tenantVehicleId
            && a.ModelVersion == modelVersion
            && a.DetectedAt >= since);
        if (Enum.TryParse<AlertType>(alertType, out var type))
            query = query.Where(a => a.AlertType == type);
        return await query.OrderByDescending(a => a.DetectedAt).FirstOrDefaultAsync(ct);
    }

    public async Task SaveChangesAsync(CancellationToken ct = default)
        => await _db.SaveChangesAsync(ct);
}

public sealed class VehicleIdMappingRepository : IVehicleIdMappingRepository
{
    private readonly FuelDbContext _db;
    public VehicleIdMappingRepository(FuelDbContext db) => _db = db;

    public async Task<int?> GetDeviceIdAsync(Guid tenantVehicleId, CancellationToken ct = default)
    {
        var mapping = await _db.VehicleIdMappings.FirstOrDefaultAsync(m => m.TenantVehicleId == tenantVehicleId, ct);
        return mapping?.DeviceVehicleId;
    }

    public async Task<Guid?> GetTenantVehicleIdAsync(int deviceVehicleId, Guid tenantId, CancellationToken ct = default)
    {
        var mapping = await _db.VehicleIdMappings
            .FirstOrDefaultAsync(m => m.DeviceVehicleId == deviceVehicleId && m.TenantId == tenantId, ct);
        return mapping?.TenantVehicleId;
    }

    public async Task AddAsync(VehicleIdMapping mapping, CancellationToken ct = default)
    {
        await _db.VehicleIdMappings.AddAsync(mapping, ct);
        await _db.SaveChangesAsync(ct);
    }
}
