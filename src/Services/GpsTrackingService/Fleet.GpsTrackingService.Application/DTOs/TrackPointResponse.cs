namespace Fleet.GpsTrackingService.Application.DTOs;

public record TrackPointResponse(
    DateTimeOffset Time,
    double Lat,
    double Lon,
    float? SpeedKph,
    float? Heading);
