using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Fleet.DriverService.Application.DTOs;
using Fleet.DriverService.Application.Services;
using Fleet.Shared.Auth.Extensions;
using Fleet.Shared.Auth.Filters;

namespace Fleet.DriverService.Api.Controllers;

/// <summary>
/// Internal service-to-service endpoints (not exposed through the public API gateway).
/// Authenticated via X-Internal-Api-Key rather than user JWTs.
/// </summary>
[ApiController]
[Route("api/internal/drivers")]
[Produces("application/json")]
[AllowAnonymous]
[InternalApiKey]
public class InternalDriversController : ControllerBase
{
    private readonly IDriverAppService _driverService;

    public InternalDriversController(IDriverAppService driverService)
    {
        _driverService = driverService;
    }

    // Internal availability check for Trip Service
    [HttpGet("{id:guid}/availability")]
    [ProducesResponseType(typeof(DriverAvailabilityCheckResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CheckAvailability(Guid id, CancellationToken ct)
    {
        var tenantId = HttpContext.ResolveInternalTenantId();
        var result = await _driverService.CheckAvailabilityAsync(id, tenantId, ct);
        if (!result.IsSuccess)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Resource Not Found",
                Detail = result.Error,
                Instance = HttpContext.Request.Path
            });
        }

        return Ok(result.Value);
    }

    // Internal available drivers query for Trip Service driver suggestions
    [HttpGet("available")]
    [ProducesResponseType(typeof(IReadOnlyList<AvailableDriverResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetAvailable(
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        CancellationToken ct = default)
    {
        if (!from.HasValue || !to.HasValue)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Bad Request / Validation Failure",
                Detail = "Query parameters 'from' and 'to' (ISO 8601 timestamps) are required.",
                Instance = HttpContext.Request.Path
            });
        }

        var tenantId = HttpContext.ResolveInternalTenantId();
        var result = await _driverService.GetAvailableAsync(tenantId, from.Value, to.Value, ct);
        if (!result.IsSuccess)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Bad Request / Validation Failure",
                Detail = result.Error,
                Instance = HttpContext.Request.Path
            });
        }

        return Ok(result.Value);
    }
}
