using Fleet.FuelService.Application.Interfaces;
using Fleet.FuelService.Domain.Enums;
using Fleet.FuelService.Infrastructure.Persistence;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Fleet.FuelService.Infrastructure.Detectors;

/// <summary>
/// ML anomaly detector — calls the Python FastAPI sidecar via IMlSidecarClient.
/// model_version = 'iforest_v1'
/// Runs in shadow mode by default (Ml:WriteAlerts=false).
/// </summary>
public sealed class MlAnomalyDetector : IAnomalyDetector
{
    public string ModelVersion => "iforest_v1";

    private readonly IMlSidecarClient _client;
    private readonly FuelDbContext _db;
    private readonly MlOptions _options;
    private readonly ILogger<MlAnomalyDetector> _logger;

    public MlAnomalyDetector(
        IMlSidecarClient client,
        FuelDbContext db,
        IOptions<MlOptions> options,
        ILogger<MlAnomalyDetector> logger)
    {
        _client = client;
        _db = db;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<AnomalyResult?> DetectAsync(ObdReadingDto reading, FuelServiceConfig config, CancellationToken ct = default)
    {
        if (!_options.Enabled)
        {
            if (_logger.IsEnabled(LogLevel.Debug))
                _logger.LogDebug("ML detector disabled — skipping inference for reading {ReadingId}", reading.ReadingId); return null;
        }

        var request = new MlPredictRequest(
            VehicleId: reading.DeviceVehicleId,
            AvgSpeed: reading.AvgSpeed,
            IdleRatio: reading.IdleRatio,
            LoadFactor: reading.LoadFactor,
            AmbientTemp: reading.AmbientTemp,
            HarshEvents: reading.HarshEvents,
            Lp100: reading.Lp100,
            ParkedDropL: reading.ParkedDropL,
            FuelUsedL: reading.FuelUsedL,
            DistanceKm: reading.DistanceKm);

        MlPredictResponse? response = null;
        string? errorMessage = null;

        try
        {
            response = await _client.PredictAsync(request, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "ML sidecar call failed for reading {ReadingId}", reading.ReadingId);
            errorMessage = ex.Message;
        }

        // Log inference telemetry
        await LogInferenceAsync(reading, response, errorMessage, ct);

        if (response is null || !response.IsAnomaly) return null;

        var alertType = ParseAlertType(response.AlertType);
        var severity = ParseSeverity(response.Severity);

        return new AnomalyResult(alertType, severity, response.AnomalyScore, response.ExpectedLp100, ModelVersion, response.Note);
    }

    private async Task LogInferenceAsync(ObdReadingDto reading, MlPredictResponse? resp, string? error, CancellationToken ct)
    {
        try
        {
            var log = new MlInferenceLog
            {
                ReadingId = reading.ReadingId,
                TenantVehicleId = reading.TenantVehicleId,
                ModelVersion = ModelVersion,
                IsAnomaly = resp?.IsAnomaly ?? false,
                AlertType = resp?.AlertType,
                Severity = resp?.Severity,
                AnomalyScore = resp?.AnomalyScore ?? 0,
                ExpectedLp100 = resp?.ExpectedLp100 ?? 0,
                AlertWritten = resp?.IsAnomaly == true && _options.WriteAlerts,
                InferredAt = DateTimeOffset.UtcNow,
                ErrorMessage = error,
            };
            _db.MlInferenceLogs.Add(log);
            await _db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to write ML inference log for reading {ReadingId}", reading.ReadingId);
        }
    }

    private static AlertType ParseAlertType(string? s) => s?.ToLowerInvariant().Replace("_", "") switch
    {
        "possiblefuelloss" => AlertType.PossibleFuelLoss,
        "sensorcheck" => AlertType.SensorCheck,
        "drivingbehavior" => AlertType.DrivingBehavior,
        _ => AlertType.HighConsumption,
    };

    private static AlertSeverity ParseSeverity(string? s) => s?.ToLowerInvariant() switch
    {
        "high" => AlertSeverity.High,
        "medium" => AlertSeverity.Medium,
        _ => AlertSeverity.Low,
    };
}

public class MlOptions
{
    public bool Enabled { get; set; } = true;
    public bool WriteAlerts { get; set; } // Shadow mode default (false)
    public string SidecarUrl { get; set; } = "http://localhost:8001";
    public int TimeoutMs { get; set; } = 500;
}
