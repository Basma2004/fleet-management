using Fleet.FuelService.Application.Services;
using Fleet.Shared.Auth;
using Fleet.Shared.Auth.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Fleet.FuelService.Api.Controllers;

[ApiController]
[Route("api/v1/fuel/alerts")]
[Authorize]
public class FuelAlertsController : ControllerBase
{
    private const int MaxPageSize = 200;

    private readonly FuelAlertService _alertService;
    private readonly ICurrentUser _currentUser;
    private readonly IHostEnvironment _environment;

    public FuelAlertsController(
        FuelAlertService alertService,
        ICurrentUser currentUser,
        IHostEnvironment environment)
    {
        _alertService = alertService;
        _currentUser = currentUser;
        _environment = environment;
    }

    private Guid TenantId => HttpContext.ResolveRequiredTenantId(_currentUser, _environment);

    private string ReviewerId => _currentUser.UserId ?? "system";

    [HttpGet]
    [Authorize(Policy = Policies.RequireFleetAccess)]
    public async Task<IActionResult> GetByTenant(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var alerts = await _alertService.GetByTenantAsync(TenantId, safePage, safePageSize, ct);
        return Ok(alerts);
    }

    [HttpGet("vehicle/{vehicleId:guid}")]
    [Authorize(Policy = Policies.RequireFleetAccess)]
    public async Task<IActionResult> GetByVehicle(
        Guid vehicleId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var alerts = await _alertService.GetByVehicleAsync(vehicleId, TenantId, safePage, safePageSize, ct);
        return Ok(alerts);
    }

    [HttpPatch("{alertId:int}/status")]
    [Authorize(Policy = Policies.RequireComplianceOfficer)]
    [EnableRateLimiting(AuthServiceExtensions.WriteRateLimitPolicy)]
    public async Task<IActionResult> UpdateStatus(
        int alertId,
        [FromBody] UpdateStatusRequest request,
        CancellationToken ct = default)
    {
        try
        {
            var alert = request.Action switch
            {
                "start_review" => await _alertService.StartReviewAsync(alertId, TenantId, ReviewerId, ct),
                "confirm" => await _alertService.ConfirmAsync(alertId, TenantId, request.Note, ReviewerId, ct),
                "dismiss" => await _alertService.DismissAsync(alertId, TenantId, request.Note, ReviewerId, ct),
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
    [Authorize(Policy = Policies.RequireComplianceOfficer)]
    [EnableRateLimiting(AuthServiceExtensions.WriteRateLimitPolicy)]
    public async Task<IActionResult> UpdateNote(
        int alertId,
        [FromBody] UpdateNoteRequest request,
        CancellationToken ct = default)
    {
        try
        {
            var alert = await _alertService.UpdateNoteAsync(alertId, TenantId, request.Note, ct);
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
