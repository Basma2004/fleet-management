using Fleet.Shared.Domain;
using Fleet.TripService.Domain.Entities;
using Fleet.TripService.Domain.Models;

namespace Fleet.TripService.Domain.Repositories;

public interface ITripRepository
{
    Task<Trip?> GetByIdAsync(Guid id, Guid tenantId, CancellationToken ct = default);
    Task<PagedResult<Trip>> GetAllAsync(Guid tenantId, TripFilter filter, PaginationParams pagination, CancellationToken ct = default);
    Task AddAsync(Trip trip, CancellationToken ct = default);
    Task UpdateAsync(Trip trip, CancellationToken ct = default);

    Task<IReadOnlyList<Trip>> GetOverlappingTripsForDriverAsync(
        Guid driverId, DateTimeOffset from, DateTimeOffset to, Guid? excludeTripId = null, CancellationToken ct = default);

    Task<IReadOnlyList<Trip>> GetOverlappingTripsForVehicleAsync(
        Guid vehicleId, DateTimeOffset from, DateTimeOffset to, Guid? excludeTripId = null, CancellationToken ct = default);

    Task<int> GetCompletedTripCountForDriverAsync(Guid driverId, DateTimeOffset since, CancellationToken ct = default);
    Task<Trip?> GetLastCompletedTripForDriverAsync(Guid driverId, Guid tenantId, CancellationToken ct = default);

    // Hybrid Trip Lifecycle queries
    Task<Trip?> GetActiveTripForVehicleAsync(Guid vehicleId, Guid tenantId, CancellationToken ct = default);
    Task<Trip?> GetNextAssignedTripForVehicleAsync(
        Guid vehicleId, Guid tenantId, DateTimeOffset atTime, TimeSpan startGraceWindow, CancellationToken ct = default);
}
