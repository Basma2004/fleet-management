using Fleet.FuelService.Application.Interfaces;
using Fleet.FuelService.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace Fleet.FuelService.Api.Controllers;

[ApiController]
[Route("api/v1/obd")]
public class ObdReadingsController : ControllerBase
{
    private readonly ObdIngestionService _ingestion;
    private readonly FuelServiceConfig _config;

    public ObdReadingsController(ObdIngestionService ingestion, FuelServiceConfig config)
    {
        _ingestion = ingestion;
        _config = config;
    }

    /// <summary>Batch ingest OBD readings. Returns 207 Multi-Status.</summary>
    [HttpPost("readings")]
    [ProducesResponseType(typeof(BatchIngestionResponse), StatusCodes.Status207MultiStatus)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> BatchIngest(
        [FromBody] List<IngestObdReadingRequest> requests,
        CancellationToken ct)
    {
        if (requests.Count == 0 || requests.Count > 500)
            return BadRequest(new { error = "Batch size must be between 1 and 500." });

        // Resolve tenant from header or JWT
        if (!Guid.TryParse(Request.Headers["X-Tenant-ID"].FirstOrDefault(), out var tenantId))
            tenantId = Guid.Empty;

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
            catch (Exception ex)
            {
                results.Add(new IngestionItemResult(req.ReadingId, 422, ex.Message, []));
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
