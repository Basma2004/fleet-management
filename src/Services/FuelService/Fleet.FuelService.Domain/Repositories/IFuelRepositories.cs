using Fleet.FuelService.Domain.Entities;

namespace Fleet.FuelService.Domain.Repositories;

public interface IObdReadingRepository
{
    Task<ObdReading?> GetByIdAsync(int readingId, CancellationToken ct = default);
    Task AddAsync(ObdReading reading, CancellationToken ct = default);
    Task<bool> ExistsAsync(int readingId, CancellationToken ct = default);
    Task<IReadOnlyList<ObdReading>> GetByVehicleAsync(Guid tenantVehicleId, int page, int pageSize, CancellationToken ct = default);
}

public interface IFuelAlertRepository
{
    Task<FuelAlert?> GetByIdAsync(int alertId, CancellationToken ct = default);
    Task<FuelAlert?> GetByIdForTenantAsync(int alertId, Guid tenantId, CancellationToken ct = default);
    Task AddAsync(FuelAlert alert, CancellationToken ct = default);
    Task<IReadOnlyList<FuelAlert>> GetByVehicleAsync(Guid tenantVehicleId, Guid tenantId, int page, int pageSize, CancellationToken ct = default);
    Task<IReadOnlyList<FuelAlert>> GetByTenantAsync(Guid tenantId, int page, int pageSize, CancellationToken ct = default);
    Task<FuelAlert?> GetLatestCooldownAlertAsync(Guid tenantVehicleId, string alertType, string modelVersion, DateTimeOffset since, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

public interface IVehicleIdMappingRepository
{
    Task<int?> GetDeviceIdAsync(Guid tenantVehicleId, CancellationToken ct = default);
    Task<Guid?> GetTenantVehicleIdAsync(int deviceVehicleId, Guid tenantId, CancellationToken ct = default);
    Task AddAsync(VehicleIdMapping mapping, CancellationToken ct = default);
}
