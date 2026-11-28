using Fleet.Shared.Domain;
using NetTopologySuite.Geometries;

namespace Fleet.GpsTrackingService.Domain.Entities;

public class Geofence : AggregateRoot
{
    private const int Wgs84Srid = 4326;

    public Guid TenantId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public Geometry Boundary { get; private set; } = null!;
    public bool Active { get; private set; } = true;

    private Geofence() { }

    public static Result<Geofence> Create(Guid tenantId, string name, Geometry boundary)
    {
        if (tenantId == Guid.Empty)
            return Result.Failure<Geofence>("Tenant ID is required.");

        if (string.IsNullOrWhiteSpace(name))
            return Result.Failure<Geofence>("Geofence name is required.");

        if (boundary is null)
            return Result.Failure<Geofence>("Geofence boundary is required.");

        if (boundary is not Polygon || !boundary.IsValid)
            return Result.Failure<Geofence>("Geofence boundary must be a valid polygon.");

        boundary.SRID = Wgs84Srid;

        var geofence = new Geofence
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = name.Trim(),
            Boundary = boundary,
            Active = true,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        return Result.Success(geofence);
    }

    public Result Deactivate()
    {
        if (!Active)
            return Result.Failure("Geofence is already inactive.");

        Active = false;
        UpdatedAt = DateTimeOffset.UtcNow;
        return Result.Success();
    }

    public bool Contains(double lat, double lon)
    {
        var point = new Point(lon, lat) { SRID = Wgs84Srid };
        return Boundary.Contains(point);
    }
}
