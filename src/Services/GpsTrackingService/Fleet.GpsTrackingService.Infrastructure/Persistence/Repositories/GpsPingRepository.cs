using Dapper;
using Fleet.GpsTrackingService.Domain.Entities;
using Fleet.GpsTrackingService.Domain.Models;
using Fleet.GpsTrackingService.Domain.Repositories;
using Fleet.Shared.Domain;
using Npgsql;

namespace Fleet.GpsTrackingService.Infrastructure.Persistence.Repositories;

public class GpsPingRepository : IGpsPingRepository
{
    private const double EarthRadiusKm = 6371.0;
    private readonly NpgsqlDataSource _dataSource;

    public GpsPingRepository(NpgsqlDataSource dataSource)
    {
        _dataSource = dataSource;
    }

    public async Task InsertAsync(GpsPing ping, CancellationToken ct = default)
    {
        const string sql = """
            INSERT INTO gps_pings (time, vehicle_id, tenant_id, lat, lon, speed_kph, heading, ignition, odometer_km, message_id, location)
            VALUES (@Time, @VehicleId, @TenantId, @Lat, @Lon, @SpeedKph, @Heading, @Ignition, @OdometerKm, @MessageId,
                    ST_SetSRID(ST_MakePoint(@Lon, @Lat), 4326)::geography)
            ON CONFLICT (message_id, time) DO NOTHING;
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(new CommandDefinition(sql, ping, cancellationToken: ct));
    }

    public async Task<bool> ExistsByMessageIdAsync(Guid messageId, CancellationToken ct = default)
    {
        const string sql = "SELECT EXISTS(SELECT 1 FROM gps_pings WHERE message_id = @MessageId);";

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<bool>(
            new CommandDefinition(sql, new { MessageId = messageId }, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<GpsPing>> GetTrackAsync(
        Guid vehicleId,
        Guid tenantId,
        DateTimeOffset from,
        DateTimeOffset to,
        PaginationParams pagination,
        CancellationToken ct = default)
    {
        const string sql = """
            SELECT
                time         AS Time,
                vehicle_id   AS VehicleId,
                tenant_id    AS TenantId,
                lat          AS Lat,
                lon          AS Lon,
                speed_kph    AS SpeedKph,
                heading      AS Heading,
                ignition     AS Ignition,
                odometer_km  AS OdometerKm,
                message_id   AS MessageId
            FROM gps_pings
            WHERE vehicle_id = @VehicleId AND tenant_id = @TenantId AND time >= @From AND time <= @To
            ORDER BY time ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<GpsPing>(new CommandDefinition(
            sql,
            new
            {
                VehicleId = vehicleId,
                TenantId = tenantId,
                From = from,
                To = to,
                Offset = (pagination.Page - 1) * pagination.PageSize,
                PageSize = pagination.PageSize
            },
            cancellationToken: ct));

        return rows.ToList();
    }

    public async Task<int> GetTrackCountAsync(
        Guid vehicleId,
        Guid tenantId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken ct = default)
    {
        const string sql = """
            SELECT COUNT(*)
            FROM gps_pings
            WHERE vehicle_id = @VehicleId AND tenant_id = @TenantId AND time >= @From AND time <= @To;
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new { VehicleId = vehicleId, TenantId = tenantId, From = from, To = to },
            cancellationToken: ct));
    }

    public async Task<DistanceCalculationResult> GetDistanceAsync(
        Guid vehicleId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken ct = default)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);

        // 1. Try odometer delta first (most accurate when vehicle hardware reports odometer_km)
        const string odometerSql = """
            SELECT
                (SELECT odometer_km FROM gps_pings
                 WHERE vehicle_id = @VehicleId AND time >= @From AND time <= @To AND odometer_km IS NOT NULL
                 ORDER BY time ASC LIMIT 1) AS StartOdometer,
                (SELECT odometer_km FROM gps_pings
                 WHERE vehicle_id = @VehicleId AND time >= @From AND time <= @To AND odometer_km IS NOT NULL
                 ORDER BY time DESC LIMIT 1) AS EndOdometer,
                (SELECT COUNT(*) FROM gps_pings
                 WHERE vehicle_id = @VehicleId AND time >= @From AND time <= @To AND odometer_km IS NOT NULL) AS OdometerCount;
            """;

        var odo = await conn.QuerySingleAsync<OdometerRangeRow>(new CommandDefinition(
            odometerSql,
            new { VehicleId = vehicleId, From = from, To = to },
            cancellationToken: ct));

        if (odo.OdometerCount >= 2 && odo.StartOdometer.HasValue && odo.EndOdometer.HasValue && odo.EndOdometer >= odo.StartOdometer)
        {
            var km = Math.Round((decimal)(odo.EndOdometer.Value - odo.StartOdometer.Value), 3);
            return new DistanceCalculationResult(km, "odometer");
        }

        // 2. Try PostGIS ST_Length along the ordered GPS line
        const string postgisSql = """
            SELECT
                COUNT(*) AS PingCount,
                ST_Length(ST_MakeLine(location::geometry ORDER BY time)::geography) / 1000.0 AS DistanceKm
            FROM gps_pings
            WHERE vehicle_id = @VehicleId AND time >= @From AND time <= @To AND location IS NOT NULL;
            """;

        var spatial = await conn.QuerySingleAsync<PostGisDistanceRow>(new CommandDefinition(
            postgisSql,
            new { VehicleId = vehicleId, From = from, To = to },
            cancellationToken: ct));

        if (spatial.PingCount >= 2 && spatial.DistanceKm.HasValue)
        {
            return new DistanceCalculationResult(Math.Round((decimal)spatial.DistanceKm.Value, 3), "postgis");
        }

        // 3. Fallback: Haversine summation over sequential (lat, lon) pings
        const string pointsSql = """
            SELECT lat AS Lat, lon AS Lon
            FROM gps_pings
            WHERE vehicle_id = @VehicleId AND time >= @From AND time <= @To
            ORDER BY time ASC;
            """;

        var points = (await conn.QueryAsync<LatLonRow>(new CommandDefinition(
            pointsSql,
            new { VehicleId = vehicleId, From = from, To = to },
            cancellationToken: ct))).ToList();

        if (points.Count < 2)
            return new DistanceCalculationResult(0m, "none");

        double totalKm = 0;
        for (int i = 1; i < points.Count; i++)
        {
            totalKm += HaversineKm(points[i - 1].Lat, points[i - 1].Lon, points[i].Lat, points[i].Lon);
        }

        return new DistanceCalculationResult(Math.Round((decimal)totalKm, 3), "haversine");
    }

    private static double HaversineKm(double lat1, double lon1, double lat2, double lon2)
    {
        var dLat = (lat2 - lat1) * Math.PI / 180.0;
        var dLon = (lon2 - lon1) * Math.PI / 180.0;
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(lat1 * Math.PI / 180.0) * Math.Cos(lat2 * Math.PI / 180.0) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return EarthRadiusKm * c;
    }

    private sealed record OdometerRangeRow(float? StartOdometer, float? EndOdometer, long OdometerCount);
    private sealed record PostGisDistanceRow(long PingCount, double? DistanceKm);
    private sealed record LatLonRow(double Lat, double Lon);
}
