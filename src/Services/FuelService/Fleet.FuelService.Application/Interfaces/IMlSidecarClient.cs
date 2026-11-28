namespace Fleet.FuelService.Application.Interfaces;

public record MlPredictRequest(
    int VehicleId,
    double AvgSpeed,
    double IdleRatio,
    double LoadFactor,
    double AmbientTemp,
    int HarshEvents,
    double Lp100,
    double ParkedDropL,
    double? FuelUsedL = null,
    double? DistanceKm = null);

public record MlPredictResponse(
    bool IsAnomaly,
    string? AlertType,
    string? Severity,
    double AnomalyScore,
    double ExpectedLp100,
    string ModelVersion,
    string? Note = null);

public interface IMlSidecarClient
{
    Task<MlPredictResponse?> PredictAsync(MlPredictRequest request, CancellationToken ct = default);
    Task<bool> IsHealthyAsync(CancellationToken ct = default);
}
