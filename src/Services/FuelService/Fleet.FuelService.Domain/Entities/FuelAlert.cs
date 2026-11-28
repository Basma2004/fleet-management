using Fleet.FuelService.Domain.Enums;
using Fleet.FuelService.Domain.Events;
using Fleet.Shared.Domain;

namespace Fleet.FuelService.Domain.Entities;

/// <summary>
/// Fuel anomaly alert. Uses neutral inspection language — never a theft verdict.
/// </summary>
public class FuelAlert : AggregateRoot
{
    public int AlertId { get; private set; }
    public Guid TenantVehicleId { get; private set; }
    public int DeviceVehicleId { get; private set; }
    public Guid TenantId { get; private set; }
    public int ReadingId { get; private set; }
    public DateTimeOffset DetectedAt { get; private set; }
    public AlertType AlertType { get; private set; }
    public AlertSeverity Severity { get; private set; }
    public double AnomalyScore { get; private set; }
    public double ObservedLp100 { get; private set; }
    public double ExpectedLp100 { get; private set; }
    public double ParkedDropL { get; private set; }
    public AlertStatus Status { get; private set; }
    public string? Note { get; private set; }
    public string ModelVersion { get; private set; } = default!;
    public string? ReviewedBy { get; private set; }
    public DateTimeOffset? ReviewedAt { get; private set; }

    private FuelAlert() { }

    public static FuelAlert Create(
        Guid tenantVehicleId, int deviceVehicleId, Guid tenantId, int readingId,
        AlertType alertType, AlertSeverity severity, double anomalyScore,
        double observedLp100, double expectedLp100, double parkedDropL,
        string modelVersion, string? note = null)
    {
        var alert = new FuelAlert
        {
            TenantVehicleId = tenantVehicleId,
            DeviceVehicleId = deviceVehicleId,
            TenantId = tenantId,
            ReadingId = readingId,
            DetectedAt = DateTimeOffset.UtcNow,
            AlertType = alertType,
            Severity = severity,
            AnomalyScore = anomalyScore,
            ObservedLp100 = observedLp100,
            ExpectedLp100 = expectedLp100,
            ParkedDropL = parkedDropL,
            Status = AlertStatus.New,
            ModelVersion = modelVersion,
            Note = note,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        alert.AddDomainEvent(new FuelAlertCreatedDomainEvent(alert));
        return alert;
    }

    public void StartReview(string reviewerId)
    {
        if (Status != AlertStatus.New)
            throw new InvalidOperationException($"Cannot start review from status '{Status}'.");
        Status = AlertStatus.UnderReview;
        ReviewedBy = reviewerId;
        ReviewedAt = DateTimeOffset.UtcNow;
        AddDomainEvent(new AlertStatusChangedDomainEvent(this, AlertStatus.New));
    }

    public void Confirm(string? note, string reviewerId)
    {
        if (Status != AlertStatus.UnderReview)
            throw new InvalidOperationException($"Cannot confirm from status '{Status}'.");
        var prev = Status;
        Status = AlertStatus.Confirmed;
        Note = note;
        ReviewedBy = reviewerId;
        ReviewedAt = DateTimeOffset.UtcNow;
        AddDomainEvent(new AlertStatusChangedDomainEvent(this, prev));
    }

    public void Dismiss(string? note, string reviewerId)
    {
        if (Status != AlertStatus.UnderReview)
            throw new InvalidOperationException($"Cannot dismiss from status '{Status}'.");
        var prev = Status;
        Status = AlertStatus.Dismissed;
        Note = note;
        ReviewedBy = reviewerId;
        ReviewedAt = DateTimeOffset.UtcNow;
        AddDomainEvent(new AlertStatusChangedDomainEvent(this, prev));
    }

    public void UpdateNote(string note) => Note = note;
}
