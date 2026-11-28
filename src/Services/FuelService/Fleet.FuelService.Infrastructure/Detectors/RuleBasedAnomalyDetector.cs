using Fleet.FuelService.Application.Interfaces;
using Fleet.FuelService.Domain.Enums;

namespace Fleet.FuelService.Infrastructure.Detectors;

/// <summary>
/// Rule-based anomaly detector — deterministic C# implementation of score.py rules.
/// model_version = 'rule-v1'
/// </summary>
public sealed class RuleBasedAnomalyDetector : IAnomalyDetector
{
    public string ModelVersion => "rule-v1";

    public Task<AnomalyResult?> DetectAsync(ObdReadingDto reading, FuelServiceConfig config, CancellationToken ct = default)
    {
        // Heuristic: compute "expected" via simple baseline (rule-based approximation)
        double expectedLp100 = ComputeRuleBasedExpected(reading);
        double ratio = reading.Lp100 / (expectedLp100 > 0 ? expectedLp100 : 1);

        bool isAnomaly = reading.ParkedDropL > config.PossibleFuelLossThresholdL
            || ratio > config.HighConsumptionMultiplier
            || ratio < 1.0 / config.SensorCheckMultiplier
            || ratio > config.SensorCheckMultiplier
            || reading.HarshEvents >= config.DrivingBehaviorHarshEventsThreshold;

        if (!isAnomaly) return Task.FromResult<AnomalyResult?>(null);

        var alertType = DetermineAlertType(reading, expectedLp100, config);
        var score = ComputeRuleBasedScore(reading, expectedLp100, config);
        var severity = DetermineSeverity(score);
        var note = BuildNote(alertType, reading, expectedLp100);

        return Task.FromResult<AnomalyResult?>(new AnomalyResult(
            alertType, severity, score, expectedLp100, ModelVersion, note));
    }

    private static double ComputeRuleBasedExpected(ObdReadingDto r)
    {
        // Simple linear model: base 8 L/100km + speed factor + load factor
        return 8.0 + (r.AvgSpeed / 100.0) * 4.0 + r.LoadFactor * 3.0 + r.IdleRatio * 2.0;
    }

    private static AlertType DetermineAlertType(ObdReadingDto r, double expected, FuelServiceConfig config)
    {
        if (r.ParkedDropL > config.PossibleFuelLossThresholdL) return AlertType.PossibleFuelLoss;
        if (r.Lp100 < expected / config.SensorCheckMultiplier || r.Lp100 > expected * config.SensorCheckMultiplier)
            return AlertType.SensorCheck;
        if (r.HarshEvents >= config.DrivingBehaviorHarshEventsThreshold) return AlertType.DrivingBehavior;
        return AlertType.HighConsumption;
    }

    private static double ComputeRuleBasedScore(ObdReadingDto r, double expected, FuelServiceConfig config)
    {
        double score = 0.5;
        double ratio = r.Lp100 / (expected > 0 ? expected : 1);
        if (r.ParkedDropL > config.PossibleFuelLossThresholdL)
            score += Math.Min(0.3, (r.ParkedDropL - config.PossibleFuelLossThresholdL) / 50.0);
        if (ratio > config.HighConsumptionMultiplier)
            score += Math.Min(0.2, (ratio - config.HighConsumptionMultiplier) / 2.0);
        if (r.HarshEvents >= config.DrivingBehaviorHarshEventsThreshold)
            score += Math.Min(0.15, (r.HarshEvents - config.DrivingBehaviorHarshEventsThreshold) / 10.0);
        return Math.Min(score, 0.95);
    }

    private static AlertSeverity DetermineSeverity(double score)
        => score switch
        {
            <= 0.55 => AlertSeverity.Low,
            <= 0.65 => AlertSeverity.Medium,
            _ => AlertSeverity.High,
        };

    private static string BuildNote(AlertType alertType, ObdReadingDto r, double expected)
        => alertType switch
        {
            AlertType.PossibleFuelLoss => $"Parked fuel drop of {r.ParkedDropL:F2}L detected — please inspect the vehicle.",
            AlertType.SensorCheck => $"Fuel consumption ratio {r.Lp100:F1} vs expected {expected:F1} L/100km — sensor inspection recommended.",
            AlertType.DrivingBehavior => $"Harsh events count {r.HarshEvents} — driving behaviour inspection recommended.",
            _ => $"Fuel consumption {r.Lp100:F1} L/100km exceeds expected {expected:F1} — inspection recommended.",
        };
}
