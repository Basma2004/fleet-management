namespace Fleet.GpsTrackingService.Application.DTOs;

public record VehicleDistanceResponse(
    Guid VehicleId,
    decimal DistanceKm,
    string Method,
    DateTimeOffset From,
    DateTimeOffset To);
