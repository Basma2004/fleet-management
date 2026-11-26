namespace Fleet.GpsTrackingService.Application.DTOs;

public record GpsPingMessage(
    Guid MessageId,
    string VehicleId,
    DateTimeOffset Timestamp,
    double Lat,
    double Lon,
    float? SpeedKph,
    float? Heading,
    bool? Ignition,
    float? OdometerKm);
