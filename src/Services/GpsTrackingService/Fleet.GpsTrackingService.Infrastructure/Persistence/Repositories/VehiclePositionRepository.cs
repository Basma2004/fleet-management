using Dapper;
using Fleet.GpsTrackingService.Domain.Entities;
using Fleet.GpsTrackingService.Domain.Models;
using Fleet.GpsTrackingService.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Fleet.GpsTrackingService.Infrastructure.Persistence.Repositories;

public class VehiclePositionRepository : IVehiclePositionRepository
{
    private readonly GpsDbContext _context;
    private readonly NpgsqlDataSource _dataSource;

    public VehiclePositionRepository(GpsDbContext context, NpgsqlDataSource dataSource)
    {
        _context = context;
        _dataSource = dataSource;
    }

    public async Task UpsertAsync(VehiclePosition position, CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO vehicle_positions (vehicle_id, tenant_id, lat, lon, speed_kph, heading, ignition, last_updated, location)
            VALUES (@VehicleId, @TenantId, @Lat, @Lon, @SpeedKph, @Heading, @Ignition, @LastUpdated,
                    ST_SetSRID(ST_MakePoint(@Lon, @Lat), 4326)::geography)
            ON CONFLICT (vehicle_id) DO UPDATE SET
                lat          = EXCLUDED.lat,
                lon          = EXCLUDED.lon,
                speed_kph    = EXCLUDED.speed_kph,
                heading      = EXCLUDED.heading,
                ignition     = EXCLUDED.ignition,
                last_updated = EXCLUDED.last_updated,
                location     = EXCLUDED.location
            WHERE vehicle_positions.tenant_id = EXCLUDED.tenant_id
              AND vehicle_positions.last_updated <= EXCLUDED.last_updated;
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(new CommandDefinition(sql, new
        {
            position.VehicleId,
            position.TenantId,
            position.Lat,
            position.Lon,
            position.SpeedKph,
            position.Heading,
            position.Ignition,
            position.LastUpdated
        }, cancellationToken: ct));
    }

    public async Task<VehiclePosition?> GetLatestAsync(Guid vehicleId, CancellationToken ct = default)
    {
        return await _context.VehiclePositions
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.VehicleId == vehicleId, ct);
    }

    public async Task<VehiclePosition?> GetLatestForTenantAsync(Guid vehicleId, Guid tenantId, CancellationToken ct = default)
    {
        return await _context.VehiclePositions
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.VehicleId == vehicleId && v.TenantId == tenantId, ct);
    }

    public async Task<IReadOnlyList<NearbyVehicleResult>> GetNearbyAsync(
    double lat,
    double lon,
    double radiusMeters,
    Guid tenantId,
    CancellationToken ct = default)
    {
        const string sql = """
            SELECT
                vehicle_id   AS VehicleId,
                tenant_id    AS TenantId,
                lat          AS Lat,
                lon          AS Lon,
                speed_kph    AS SpeedKph,
                heading      AS Heading,
                ignition     AS Ignition,
                last_updated AS LastUpdated,
                ST_Distance(location, ST_SetSRID(ST_MakePoint(@Lon, @Lat), 4326)::geography) AS DistanceMeters
            FROM vehicle_positions
            WHERE tenant_id = @TenantId
              AND ST_DWithin(location, ST_SetSRID(ST_MakePoint(@Lon, @Lat), 4326)::geography, @RadiusMeters)
            ORDER BY DistanceMeters ASC;
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<NearbyRow>(new CommandDefinition(
            sql,
            new { Lat = lat, Lon = lon, RadiusMeters = radiusMeters, TenantId = tenantId },
            cancellationToken: ct));

        return rows.Select(r => new NearbyVehicleResult(
            r.VehicleId,
            r.TenantId,
            r.Lat,
            r.Lon,
            r.SpeedKph,
            r.Heading,
            r.Ignition,
            new DateTimeOffset(DateTime.SpecifyKind(r.LastUpdated, DateTimeKind.Utc)),
            r.DistanceMeters)).ToList();
    }

    private sealed class NearbyRow
    {
        public Guid VehicleId { get; init; }
        public Guid TenantId { get; init; }
        public double Lat { get; init; }
        public double Lon { get; init; }
        public float? SpeedKph { get; init; }
        public float? Heading { get; init; }
        public bool? Ignition { get; init; }
        public DateTime LastUpdated { get; init; }
        public double DistanceMeters { get; init; }
    }
}
