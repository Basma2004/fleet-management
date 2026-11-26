namespace Fleet.GpsTrackingService.Domain.Models;

public record NearbyVehicleResult(
    Guid VehicleId,
    Guid TenantId,
    double Lat,
    double Lon,
    float? SpeedKph,
    float? Heading,
    bool? Ignition,
    DateTimeOffset LastUpdated,
    double DistanceMeters);
