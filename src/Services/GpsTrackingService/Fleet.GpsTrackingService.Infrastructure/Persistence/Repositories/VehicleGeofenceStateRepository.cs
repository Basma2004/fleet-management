using Dapper;
using Fleet.GpsTrackingService.Domain.Entities;
using Fleet.GpsTrackingService.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Fleet.GpsTrackingService.Infrastructure.Persistence.Repositories;

public class VehicleGeofenceStateRepository : IVehicleGeofenceStateRepository
{
    private readonly GpsDbContext _context;
    private readonly NpgsqlDataSource _dataSource;

    public VehicleGeofenceStateRepository(GpsDbContext context, NpgsqlDataSource dataSource)
    {
        _context = context;
        _dataSource = dataSource;
    }

    public async Task<IReadOnlyList<VehicleGeofenceState>> GetStatesAsync(
        Guid vehicleId,
        CancellationToken ct = default)
    {
        return await _context.VehicleGeofenceStates
            .AsNoTracking()
            .Where(s => s.VehicleId == vehicleId)
            .ToListAsync(ct);
    }

    public async Task UpsertAsync(
        Guid vehicleId,
        Guid geofenceId,
        bool isInside,
        DateTimeOffset timestamp,
        CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO vehicle_geofence_state (vehicle_id, geofence_id, is_inside, last_checked)
            VALUES (@VehicleId, @GeofenceId, @IsInside, @LastChecked)
            ON CONFLICT (vehicle_id, geofence_id) DO UPDATE SET
                is_inside    = EXCLUDED.is_inside,
                last_checked = EXCLUDED.last_checked;
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(new CommandDefinition(sql, new
        {
            VehicleId = vehicleId,
            GeofenceId = geofenceId,
            IsInside = isInside,
            LastChecked = timestamp
        }, cancellationToken: ct));
    }
}
