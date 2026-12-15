using Fleet.FuelService.Application.Interfaces;
using Fleet.FuelService.Application.Services;
using Fleet.Shared.Auth;
using Fleet.Shared.Auth.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Fleet.FuelService.Api.Controllers;

[ApiController]
[Route("api/v1/obd")]
[Authorize(Policy = Policies.ManageVehiclesAndDrivers)]
public class ObdReadingsController : ControllerBase
{
    private readonly ObdIngestionService _ingestion;
    private readonly FuelServiceConfig _config;
    private readonly ICurrentUser _currentUser;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<ObdReadingsController> _logger;

    public ObdReadingsController(
        ObdIngestionService ingestion,
        FuelServiceConfig config,
        ICurrentUser currentUser,
        IHostEnvironment environment,
        ILogger<ObdReadingsController> logger)
    {
        _ingestion = ingestion;
        _config = config;
        _currentUser = currentUser;
        _environment = environment;
        _logger = logger;
    }

    /// <summary>Batch ingest OBD readings. Returns 207 Multi-Status.</summary>
    [HttpPost("readings")]
    [EnableRateLimiting(AuthServiceExtensions.WriteRateLimitPolicy)]
    [ProducesResponseType(typeof(BatchIngestionResponse), StatusCodes.Status207MultiStatus)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> BatchIngest(
        [FromBody] List<IngestObdReadingRequest> requests,
        CancellationToken ct)
    {
        if (requests.Count == 0 || requests.Count > 500)
            return BadRequest(new { error = "Batch size must be between 1 and 500." });

        var tenantId = HttpContext.ResolveRequiredTenantId(_currentUser, _environment);
        var config = _config;
        var results = new List<IngestionItemResult>();

        foreach (var req in requests)
        {
            try
            {
                var cmd = new IngestObdReadingCommand(
                    req.ReadingId, req.TenantVehicleId, tenantId,
                    req.Ts, req.DistanceKm, req.AvgSpeed, req.IdleRatio,
                    req.LoadFactor, req.AmbientTemp, req.HarshEvents,
                    req.Lp100, req.ParkedDropL, req.FuelUsedL, req.DeviceVehicleId);

                var result = await _ingestion.IngestAsync(cmd, config, ct);
                results.Add(new IngestionItemResult(req.ReadingId, result.IsDuplicate ? 200 : 201, null, result.AlertIds));
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Validation failed for OBD reading {ReadingId}", req.ReadingId);
                results.Add(new IngestionItemResult(req.ReadingId, 422, "Invalid OBD reading payload.", []));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to ingest OBD reading {ReadingId}", req.ReadingId);
                results.Add(new IngestionItemResult(req.ReadingId, 422, "Failed to process OBD reading.", []));
            }
        }

        return StatusCode(StatusCodes.Status207MultiStatus, new BatchIngestionResponse(results));
    }
}

public record IngestObdReadingRequest(
    int ReadingId,
    Guid TenantVehicleId,
    int? DeviceVehicleId,
    DateTimeOffset Ts,
    double DistanceKm,
    double AvgSpeed,
    double IdleRatio,
    double LoadFactor,
    double AmbientTemp,
    int HarshEvents,
    double Lp100,
    double ParkedDropL,
    double FuelUsedL);

public record BatchIngestionResponse(List<IngestionItemResult> Results);
public record IngestionItemResult(int ReadingId, int Status, string? Error, IReadOnlyList<int> AlertIds);
