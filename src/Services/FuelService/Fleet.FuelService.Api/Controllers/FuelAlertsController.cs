using Fleet.FuelService.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace Fleet.FuelService.Api.Controllers;

[ApiController]
[Route("api/v1/fuel/alerts")]
public class FuelAlertsController : ControllerBase
{
    private readonly FuelAlertService _alertService;

    public FuelAlertsController(FuelAlertService alertService) => _alertService = alertService;

    [HttpGet]
    public async Task<IActionResult> GetByTenant(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        if (!Guid.TryParse(Request.Headers["X-Tenant-ID"].FirstOrDefault(), out var tenantId))
            return BadRequest(new { error = "X-Tenant-ID header required." });
        var alerts = await _alertService.GetByTenantAsync(tenantId, page, pageSize, ct);
        return Ok(alerts);
    }

    [HttpGet("vehicle/{vehicleId:guid}")]
    public async Task<IActionResult> GetByVehicle(
        Guid vehicleId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var alerts = await _alertService.GetByVehicleAsync(vehicleId, page, pageSize, ct);
        return Ok(alerts);
    }

    [HttpPatch("{alertId:int}/status")]
    public async Task<IActionResult> UpdateStatus(
        int alertId,
        [FromBody] UpdateStatusRequest request,
        CancellationToken ct = default)
    {
        try
        {
            var reviewerId = User.Identity?.Name ?? "system";
            var alert = request.Action switch
            {
                "start_review" => await _alertService.StartReviewAsync(alertId, reviewerId, ct),
                "confirm" => await _alertService.ConfirmAsync(alertId, request.Note, reviewerId, ct),
                "dismiss" => await _alertService.DismissAsync(alertId, request.Note, reviewerId, ct),
                _ => null
            };
            if (alert is null) return BadRequest(new { error = $"Unknown action '{request.Action}'." });
            return Ok(new { alertId = alert.AlertId, status = alert.Status.ToString() });
        }
        catch (InvalidOperationException ex)
        {
            return UnprocessableEntity(new { error = ex.Message });
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpPatch("{alertId:int}/note")]
    public async Task<IActionResult> UpdateNote(
        int alertId,
        [FromBody] UpdateNoteRequest request,
        CancellationToken ct = default)
    {
        try
        {
            var alert = await _alertService.UpdateNoteAsync(alertId, request.Note, ct);
            return Ok(new { alertId = alert.AlertId });
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }
}

public record UpdateStatusRequest(string Action, string? Note = null);
public record UpdateNoteRequest(string Note);
