namespace Fleet.GpsTrackingService.Application.DTOs;

public record VehicleLocationResponse(
    double Lat,
    double Lon,
    float? SpeedKph,
    float? Heading,
    bool? Ignition,
    DateTimeOffset LastUpdated,
    bool IsStale);
