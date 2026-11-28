using NetTopologySuite.Geometries;

namespace Fleet.GpsTrackingService.Domain.Entities;

public class VehiclePosition
{
    private const int Wgs84Srid = 4326;

    public Guid VehicleId { get; private set; }
    public Guid TenantId { get; private set; }
    public double Lat { get; private set; }
    public double Lon { get; private set; }
    public float? SpeedKph { get; private set; }
    public float? Heading { get; private set; }
    public bool? Ignition { get; private set; }
    public DateTimeOffset LastUpdated { get; private set; }
    public Point Location { get; private set; } = null!;

    public bool IsStale => DateTimeOffset.UtcNow - LastUpdated > TimeSpan.FromMinutes(5);

    private VehiclePosition() { }

    public static VehiclePosition Create(
        Guid vehicleId,
        Guid tenantId,
        double lat,
        double lon,
        float? speedKph,
        float? heading,
        bool? ignition,
        DateTimeOffset timestamp)
    {
        return new VehiclePosition
        {
            VehicleId = vehicleId,
            TenantId = tenantId,
            Lat = lat,
            Lon = lon,
            SpeedKph = speedKph,
            Heading = heading,
            Ignition = ignition,
            LastUpdated = timestamp,
            Location = new Point(lon, lat) { SRID = Wgs84Srid }
        };
    }

    public void Update(
        double lat,
        double lon,
        float? speedKph,
        float? heading,
        bool? ignition,
        DateTimeOffset timestamp)
    {
        Lat = lat;
        Lon = lon;
        SpeedKph = speedKph;
        Heading = heading;
        Ignition = ignition;
        LastUpdated = timestamp;
        Location = new Point(lon, lat) { SRID = Wgs84Srid };
    }
}
