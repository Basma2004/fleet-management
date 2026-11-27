using Fleet.FuelService.Domain.Enums;

namespace Fleet.FuelService.Application.Interfaces;

public record AnomalyResult(
    AlertType AlertType,
    AlertSeverity Severity,
    double AnomalyScore,
    double ExpectedLp100,
    string ModelVersion,
    string? Note = null);

public interface IAnomalyDetector
{
    string ModelVersion { get; }
    Task<AnomalyResult?> DetectAsync(ObdReadingDto reading, FuelServiceConfig config, CancellationToken ct = default);
}
