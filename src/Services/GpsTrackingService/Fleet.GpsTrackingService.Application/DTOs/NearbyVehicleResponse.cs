namespace Fleet.GpsTrackingService.Application.DTOs;

public record NearbyVehicleResponse(
    Guid VehicleId,
    double Lat,
    double Lon,
    double DistanceMeters,
    float? SpeedKph,
    DateTimeOffset LastUpdated);
