using Fleet.Shared.Domain;
using Fleet.TripService.Domain.Entities;
using Fleet.TripService.Domain.Enums;
using Fleet.TripService.Domain.Models;
using Fleet.TripService.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Fleet.TripService.Infrastructure.Persistence.Repositories;

public class TripRepository : ITripRepository
{
    private readonly TripDbContext _context;

    public TripRepository(TripDbContext context)
    {
        _context = context;
    }

    public async Task<Trip?> GetByIdAsync(Guid id, Guid tenantId, CancellationToken ct = default)
    {
        return await _context.Trips
            .FirstOrDefaultAsync(t => t.Id == id && t.TenantId == tenantId, ct);
    }

    public async Task<PagedResult<Trip>> GetAllAsync(
        Guid tenantId,
        TripFilter filter,
        PaginationParams pagination,
        CancellationToken ct = default)
    {
        var query = _context.Trips
            .AsNoTracking()
            .Where(t => t.TenantId == tenantId);

        if (filter.Status.HasValue)
            query = query.Where(t => t.Status == filter.Status.Value);

        if (filter.TripType.HasValue)
            query = query.Where(t => t.TripType == filter.TripType.Value);

        if (filter.DriverId.HasValue)
            query = query.Where(t => t.DriverId == filter.DriverId.Value);

        if (filter.VehicleId.HasValue)
            query = query.Where(t => t.VehicleId == filter.VehicleId.Value);

        if (filter.From.HasValue)
            query = query.Where(t => t.PlannedEnd >= filter.From.Value);

        if (filter.To.HasValue)
            query = query.Where(t => t.PlannedStart <= filter.To.Value);

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(t => t.CreatedAt)
            .Skip((pagination.Page - 1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .ToListAsync(ct);

        return new PagedResult<Trip>(items, totalCount, pagination.Page, pagination.PageSize);
    }

    public async Task AddAsync(Trip trip, CancellationToken ct = default)
    {
        await _context.Trips.AddAsync(trip, ct);
        await _context.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Trip trip, CancellationToken ct = default)
    {
        _context.Trips.Update(trip);
        await _context.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<Trip>> GetOverlappingTripsForDriverAsync(
        Guid driverId,
        DateTimeOffset from,
        DateTimeOffset to,
        Guid? excludeTripId = null,
        CancellationToken ct = default)
    {
        return await _context.Trips
            .AsNoTracking()
            .Where(t =>
                t.DriverId == driverId &&
                t.Status != TripStatus.Cancelled &&
                t.Status != TripStatus.Completed &&
                (!excludeTripId.HasValue || t.Id != excludeTripId.Value) &&
                t.PlannedStart < to &&
                t.PlannedEnd > from)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Trip>> GetOverlappingTripsForVehicleAsync(
        Guid vehicleId,
        DateTimeOffset from,
        DateTimeOffset to,
        Guid? excludeTripId = null,
        CancellationToken ct = default)
    {
        return await _context.Trips
            .AsNoTracking()
            .Where(t =>
                t.VehicleId == vehicleId &&
                t.Status != TripStatus.Cancelled &&
                t.Status != TripStatus.Completed &&
                (!excludeTripId.HasValue || t.Id != excludeTripId.Value) &&
                t.PlannedStart < to &&
                t.PlannedEnd > from)
            .ToListAsync(ct);
    }

    public async Task<int> GetCompletedTripCountForDriverAsync(
        Guid driverId,
        DateTimeOffset since,
        CancellationToken ct = default)
    {
        return await _context.Trips
            .AsNoTracking()
            .CountAsync(t =>
                t.DriverId == driverId &&
                t.Status == TripStatus.Completed &&
                t.ActualEnd >= since, ct);
    }

    public async Task<Trip?> GetLastCompletedTripForDriverAsync(
        Guid driverId,
        Guid tenantId,
        CancellationToken ct = default)
    {
        return await _context.Trips
            .AsNoTracking()
            .Where(t =>
                t.DriverId == driverId &&
                t.TenantId == tenantId &&
                t.Status == TripStatus.Completed &&
                t.VehicleId != null)
            .OrderByDescending(t => t.ActualEnd)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<Trip?> GetActiveTripForVehicleAsync(
        Guid vehicleId,
        Guid tenantId,
        CancellationToken ct = default)
    {
        return await _context.Trips
            .FirstOrDefaultAsync(t =>
                t.VehicleId == vehicleId &&
                t.TenantId == tenantId &&
                t.Status == TripStatus.InProgress, ct);
    }

    public async Task<Trip?> GetNextAssignedTripForVehicleAsync(
        Guid vehicleId,
        Guid tenantId,
        DateTimeOffset atTime,
        TimeSpan startGraceWindow,
        CancellationToken ct = default)
    {
        var windowStart = atTime - startGraceWindow;
        var windowEnd = atTime + startGraceWindow;

        return await _context.Trips
            .Where(t =>
                t.VehicleId == vehicleId &&
                t.TenantId == tenantId &&
                t.Status == TripStatus.Assigned &&
                t.TripType == TripType.Scheduled &&
                t.PlannedStart >= windowStart &&
                t.PlannedStart <= windowEnd)
            .OrderBy(t => t.PlannedStart)
            .FirstOrDefaultAsync(ct);
    }
}
