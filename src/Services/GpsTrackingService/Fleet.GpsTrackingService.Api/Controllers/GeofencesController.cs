using Fleet.GpsTrackingService.Application.DTOs;
using Fleet.GpsTrackingService.Application.Services;
using Fleet.Shared.Auth;
using Fleet.Shared.Auth.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Fleet.GpsTrackingService.Api.Controllers;

[ApiController]
[Route("api/v1/geofences")]
[Produces("application/json")]
[Authorize]
public class GeofencesController : ControllerBase
{
    private readonly IGeofenceService _geofenceService;
    private readonly ICurrentUser _currentUser;
    private readonly IHostEnvironment _environment;

    public GeofencesController(
        IGeofenceService geofenceService,
        ICurrentUser currentUser,
        IHostEnvironment environment)
    {
        _geofenceService = geofenceService;
        _currentUser = currentUser;
        _environment = environment;
    }

    private Guid TenantId => HttpContext.ResolveRequiredTenantId(_currentUser, _environment);

    private string ActorId => _currentUser.UserId ?? "system";

    // GPS-05: Create geofence
    [HttpPost]
    [Authorize(Policy = Policies.RequireFleetManager)]
    [EnableRateLimiting(AuthServiceExtensions.WriteRateLimitPolicy)]
    [ProducesResponseType(typeof(GeofenceResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(
        [FromBody] CreateGeofenceRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        _ = idempotencyKey;

        var result = await _geofenceService.CreateAsync(TenantId, request, ActorId, ct);
        if (!result.IsSuccess)
            return MapError(result.Error!);

        return CreatedAtAction(nameof(GetById), new { id = result.Value.Id }, result.Value);
    }

    // GPS-05: List active geofences
    [HttpGet]
    [Authorize(Policy = Policies.RequireFleetAccess)]
    [ProducesResponseType(typeof(IReadOnlyList<GeofenceResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var result = await _geofenceService.GetActiveByTenantAsync(TenantId, ct);
        return Ok(result.Value);
    }

    // GPS-05: Get geofence by ID
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Policies.RequireFleetAccess)]
    [ProducesResponseType(typeof(GeofenceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await _geofenceService.GetByIdAsync(id, TenantId, ct);
        if (!result.IsSuccess)
            return MapError(result.Error!);

        return Ok(result.Value);
    }

    // GPS-05: Deactivate geofence
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.RequireFleetManager)]
    [EnableRateLimiting(AuthServiceExtensions.WriteRateLimitPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken ct)
    {
        var result = await _geofenceService.DeactivateAsync(id, TenantId, ActorId, ct);
        if (!result.IsSuccess)
            return MapError(result.Error!);

        return NoContent();
    }

    private IActionResult MapError(string error)
    {
        if (error.Contains("not found", StringComparison.OrdinalIgnoreCase))
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Resource Not Found",
                Detail = error,
                Instance = HttpContext.Request.Path
            });
        }

        return BadRequest(new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Bad Request / Validation Failure",
            Detail = error,
            Instance = HttpContext.Request.Path
        });
    }
}
