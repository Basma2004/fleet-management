using Fleet.GpsTrackingService.Application.DTOs;
using Fleet.GpsTrackingService.Application.Services;
using Fleet.Shared.Auth;
using Fleet.Shared.Domain;
using Microsoft.AspNetCore.Mvc;

namespace Fleet.GpsTrackingService.Api.Controllers;

[ApiController]
[Route("api/v1/vehicles")]
[Produces("application/json")]
public class VehicleLocationController : ControllerBase
{
    private readonly IGpsQueryService _queryService;
    private readonly ICurrentUser _currentUser;

    public VehicleLocationController(IGpsQueryService queryService, ICurrentUser currentUser)
    {
        _queryService = queryService;
        _currentUser = currentUser;
    }

    private Guid TenantId
    {
        get
        {
            if (Guid.TryParse(_currentUser.TenantId, out var id))
                return id;

            if (Request.Headers.TryGetValue("X-Tenant-ID", out var headerVal) &&
                Guid.TryParse(headerVal.FirstOrDefault(), out var headerId))
                return headerId;

            return Guid.Parse("11111111-1111-1111-1111-111111111111");
        }
    }

    // GPS-03: Latest known position
    [HttpGet("{id:guid}/location")]
    [ProducesResponseType(typeof(VehicleLocationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetLocation(Guid id, CancellationToken ct)
    {
        var result = await _queryService.GetLatestLocationAsync(id, ct);
        if (!result.IsSuccess)
            return MapError(result.Error!);

        return Ok(result.Value);
    }

    // GPS-04: Historical trace (paginated, max 7-day window)
    [HttpGet("{id:guid}/track")]
    [ProducesResponseType(typeof(PagedResult<TrackPointResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetTrack(
        Guid id,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        if (!from.HasValue || !to.HasValue)
            return BadRequestProblem("Query parameters 'from' and 'to' (ISO 8601) are required.");

        var pagination = new PaginationParams { Page = page, PageSize = pageSize };
        var result = await _queryService.GetTrackAsync(id, from.Value, to.Value, pagination, ct);
        if (!result.IsSuccess)
            return MapError(result.Error!);

        return Ok(result.Value);
    }

    // GPS-06: Vehicles within radius (PostGIS ST_DWithin)
    [HttpGet("nearby")]
    [ProducesResponseType(typeof(IReadOnlyList<NearbyVehicleResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetNearby(
        [FromQuery] double? lat,
        [FromQuery] double? lon,
        [FromQuery] double? radiusMeters,
        CancellationToken ct = default)
    {
        if (!lat.HasValue || !lon.HasValue || !radiusMeters.HasValue)
            return BadRequestProblem("Query parameters 'lat', 'lon', and 'radiusMeters' are required.");

        var result = await _queryService.GetNearbyVehiclesAsync(
            lat.Value, lon.Value, radiusMeters.Value, TenantId, ct);

        if (!result.IsSuccess)
            return MapError(result.Error!);

        return Ok(result.Value);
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

        return BadRequestProblem(error);
    }

    private BadRequestObjectResult BadRequestProblem(string detail) =>
        BadRequest(new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Bad Request / Validation Failure",
            Detail = detail,
            Instance = HttpContext.Request.Path
        });
}
