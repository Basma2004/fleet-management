using Fleet.GpsTrackingService.Application.DTOs;
using Fleet.GpsTrackingService.Application.Services;
using Fleet.Shared.Auth.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fleet.GpsTrackingService.Api.Controllers;

[ApiController]
[Route("api/internal/vehicles")]
[Produces("application/json")]
[AllowAnonymous]
[InternalApiKey]
public class InternalVehiclesController : ControllerBase
{
    private readonly IGpsQueryService _queryService;

    public InternalVehiclesController(IGpsQueryService queryService)
    {
        _queryService = queryService;
    }

    // Used by Trip Service for driver proximity ranking
    [HttpGet("{id:guid}/position")]
    [ProducesResponseType(typeof(VehicleLocationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPosition(Guid id, CancellationToken ct)
    {
        var result = await _queryService.GetLatestLocationAsync(id, ct);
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

    // GPS-08: Used by Trip Service (Hybrid Trip Lifecycle) to calculate DistanceKm on trip completion
    [HttpGet("{id:guid}/distance")]
    [ProducesResponseType(typeof(VehicleDistanceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetDistance(
        Guid id,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        CancellationToken ct)
    {
        if (!from.HasValue || !to.HasValue)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Bad Request / Validation Failure",
                Detail = "Query parameters 'from' and 'to' (ISO 8601) are required.",
                Instance = HttpContext.Request.Path
            });
        }

        var result = await _queryService.GetDistanceAsync(id, from.Value, to.Value, ct);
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
