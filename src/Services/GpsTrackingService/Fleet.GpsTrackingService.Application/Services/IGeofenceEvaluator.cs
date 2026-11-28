namespace Fleet.GpsTrackingService.Application.Services;

public interface IGeofenceEvaluator
{
    Task EvaluateAsync(
        Guid vehicleId,
        Guid tenantId,
        double lat,
        double lon,
        DateTimeOffset timestamp,
        CancellationToken ct = default);
}
