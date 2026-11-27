using Fleet.FuelService.Application.Interfaces;
using Fleet.FuelService.Domain.Entities;
using Fleet.FuelService.Domain.Enums;
using Fleet.FuelService.Domain.Repositories;
using Microsoft.Extensions.Logging;

namespace Fleet.FuelService.Application.Services;

/// <summary>
/// Orchestrates OBD reading ingestion:
/// validate → persist (idempotent) → run detectors in parallel → write alerts → publish events.
/// </summary>
public sealed class ObdIngestionService
{
    private readonly IObdReadingRepository _readings;
    private readonly IFuelAlertRepository _alerts;
    private readonly IVehicleIdMappingRepository _mappings;
    private readonly IEnumerable<IAnomalyDetector> _detectors;
    private readonly ILogger<ObdIngestionService> _logger;

    public ObdIngestionService(
        IObdReadingRepository readings,
        IFuelAlertRepository alerts,
        IVehicleIdMappingRepository mappings,
        IEnumerable<IAnomalyDetector> detectors,
        ILogger<ObdIngestionService> logger)
    {
        _readings = readings;
        _alerts = alerts;
        _mappings = mappings;
        _detectors = detectors;
        _logger = logger;
    }

    public async Task<IngestionResult> IngestAsync(IngestObdReadingCommand cmd, FuelServiceConfig config, CancellationToken ct = default)
    {
        // Idempotency
        if (await _readings.ExistsAsync(cmd.ReadingId, ct))
        {
            if (_logger.IsEnabled(LogLevel.Debug))
                _logger.LogDebug("Reading {ReadingId} already exists — skipping", cmd.ReadingId);
            return IngestionResult.Duplicate(cmd.ReadingId);
        }

        // Map UUID → device int ID (or use provided)
        int deviceId = cmd.DeviceVehicleId ?? await ResolveDeviceIdAsync(cmd.TenantVehicleId, cmd.TenantId, ct);

        var reading = ObdReading.Create(
            cmd.ReadingId, cmd.TenantVehicleId, deviceId, cmd.TenantId,
            cmd.Ts, cmd.DistanceKm, cmd.AvgSpeed, cmd.IdleRatio,
            cmd.LoadFactor, cmd.AmbientTemp, cmd.HarshEvents,
            cmd.Lp100, cmd.ParkedDropL, cmd.FuelUsedL);

        await _readings.AddAsync(reading, ct);

        var dto = new ObdReadingDto(
            reading.ReadingId, reading.TenantVehicleId, reading.DeviceVehicleId, reading.TenantId,
            reading.Ts, reading.DistanceKm, reading.AvgSpeed, reading.IdleRatio,
            reading.LoadFactor, reading.AmbientTemp, reading.HarshEvents,
            reading.Lp100, reading.ParkedDropL, reading.FuelUsedL);

        // Run detectors in parallel
        var detectorTasks = _detectors.Select(d => RunDetectorAsync(d, dto, config, ct)).ToList();
        var results = await Task.WhenAll(detectorTasks);

        // Write alerts for non-null results respecting cooldown + shadow mode
        var createdAlerts = new List<FuelAlert>();
        foreach (var result in results.Where(r => r is not null))
        {
            if (!ShouldWriteAlert(result!, config)) continue;
            var cooldownSince = DateTimeOffset.UtcNow.AddHours(-config.AlertCooldownHours);
            var existing = await _alerts.GetLatestCooldownAlertAsync(
                cmd.TenantVehicleId, result!.AlertType.ToString(), result.ModelVersion, cooldownSince, ct);
            if (existing is not null)
            {
                if (_logger.IsEnabled(LogLevel.Debug))
                    _logger.LogDebug("Alert cooldown active for {AlertType}/{ModelVersion} on vehicle {VehicleId}",
                        result.AlertType, result.ModelVersion, cmd.TenantVehicleId);
                continue;
            }

            var alert = FuelAlert.Create(
                cmd.TenantVehicleId, deviceId, cmd.TenantId,
                cmd.ReadingId, result.AlertType, result.Severity,
                result.AnomalyScore, cmd.Lp100, result.ExpectedLp100,
                cmd.ParkedDropL, result.ModelVersion, result.Note);
            await _alerts.AddAsync(alert, ct);
            createdAlerts.Add(alert);
        }

        reading.MarkProcessed();
        await _alerts.SaveChangesAsync(ct);

        var alertIds = createdAlerts.Select(a => a.AlertId).ToList();
        return IngestionResult.Success(cmd.ReadingId, alertIds);

    }

    private static bool ShouldWriteAlert(AnomalyResult result, FuelServiceConfig config)
    {
        const string mlVersion = "iforest_v1";
        if (result.ModelVersion == mlVersion && !config.MlWriteAlerts) return false;
        return true;
    }

    private async Task<AnomalyResult?> RunDetectorAsync(IAnomalyDetector detector, ObdReadingDto dto, FuelServiceConfig config, CancellationToken ct)
    {
        try
        {
            return await detector.DetectAsync(dto, config, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Detector {Detector} failed — continuing without its result", detector.GetType().Name);
            return null;
        }
    }

    private async Task<int> ResolveDeviceIdAsync(Guid tenantVehicleId, Guid tenantId, CancellationToken ct)
    {
        var deviceId = await _mappings.GetDeviceIdAsync(tenantVehicleId, ct);
        if (deviceId.HasValue) return deviceId.Value;
        // Default: use hash-based deterministic mapping for dev/unknown vehicles
        return Math.Abs(tenantVehicleId.GetHashCode() % 100000);
    }
}

public record IngestObdReadingCommand(
    int ReadingId,
    Guid TenantVehicleId,
    Guid TenantId,
    DateTimeOffset Ts,
    double DistanceKm,
    double AvgSpeed,
    double IdleRatio,
    double LoadFactor,
    double AmbientTemp,
    int HarshEvents,
    double Lp100,
    double ParkedDropL,
    double FuelUsedL,
    int? DeviceVehicleId = null);

public record IngestionResult(int ReadingId, bool IsDuplicate, IReadOnlyList<int> AlertIds)
{
    public static IngestionResult Success(int readingId, List<int> alertIds)
        => new(readingId, false, alertIds);
    public static IngestionResult Duplicate(int readingId)
        => new(readingId, true, Array.Empty<int>());
}
