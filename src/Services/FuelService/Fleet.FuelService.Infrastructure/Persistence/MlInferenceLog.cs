namespace Fleet.FuelService.Infrastructure.Persistence;

/// <summary>
/// Logs every ML inference for auditing and evaluation (never on ingestion critical path).
/// Plain POCO — not a Domain entity.
/// </summary>
public class MlInferenceLog
{
    public int Id { get; set; }
    public int ReadingId { get; set; }
    public Guid TenantVehicleId { get; set; }
    public string ModelVersion { get; set; } = default!;
    public bool IsAnomaly { get; set; }
    public string? AlertType { get; set; }
    public string? Severity { get; set; }
    public double AnomalyScore { get; set; }
    public double ExpectedLp100 { get; set; }
    public bool AlertWritten { get; set; }
    public DateTimeOffset InferredAt { get; set; }
    public string? ErrorMessage { get; set; }
}
