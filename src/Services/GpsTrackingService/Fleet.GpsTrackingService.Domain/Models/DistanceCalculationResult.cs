namespace Fleet.GpsTrackingService.Domain.Models;

public record DistanceCalculationResult(
    decimal DistanceKm,
    string Method);
