using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Fleet.DriverService.Application.DTOs;
using Fleet.DriverService.Application.Services;
using Fleet.DriverService.Domain.Enums;
using Fleet.DriverService.Domain.Models;
using Fleet.Shared.Auth;
using Fleet.Shared.Auth.Extensions;
using Fleet.Shared.Domain;

namespace Fleet.DriverService.Api.Controllers;

[ApiController]
[Route("api/v1/drivers")]
[Produces("application/json")]
[Authorize]
public class DriversController : ControllerBase
{
    private readonly IDriverAppService _driverService;
    private readonly ICurrentUser _currentUser;
    private readonly IHostEnvironment _environment;

    public DriversController(
        IDriverAppService driverService,
        ICurrentUser currentUser,
        IHostEnvironment environment)
    {
        _driverService = driverService;
        _currentUser = currentUser;
        _environment = environment;
    }

    private Guid TenantId => HttpContext.ResolveRequiredTenantId(_currentUser, _environment);

    private string ActorId => _currentUser.UserId ?? "system";

    // DRV-01: Create Driver
    [HttpPost]
    [Authorize(Policy = Policies.ManageVehiclesAndDrivers)]
    [EnableRateLimiting(AuthServiceExtensions.WriteRateLimitPolicy)]
    [ProducesResponseType(typeof(DriverResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(
        [FromBody] CreateDriverRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        _ = idempotencyKey;

        var result = await _driverService.CreateAsync(TenantId, request, ActorId, ct);
        if (!result.IsSuccess)
            return MapErrorToResponse(result.Error!);

        return CreatedAtAction(nameof(GetById), new { id = result.Value.Id }, result.Value);
    }

    // DRV-01: List Active Drivers (Paginated & Filtered)
    [HttpGet]
    [Authorize(Policy = Policies.ViewLiveMap)]
    [ProducesResponseType(typeof(PagedResult<DriverResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] DriverStatus? status,
        [FromQuery] string? fullName,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        var filter = new DriverFilter(status, fullName);
        var pagination = new PaginationParams { Page = page, PageSize = pageSize };

        var result = await _driverService.GetAllAsync(TenantId, filter, pagination, ct);
        return Ok(result.Value);
    }

    // DRV-03: Query Available Drivers
    [HttpGet("available")]
    [Authorize(Policy = Policies.ViewLiveMap)]
    [ProducesResponseType(typeof(IReadOnlyList<AvailableDriverResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAvailable(
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        [FromQuery] double? lat,
        [FromQuery] double? lon,
        CancellationToken ct = default)
    {
        // Reserved for Phase 5 proximity ranking
        _ = lat;
        _ = lon;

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

        var result = await _driverService.GetAvailableAsync(TenantId, from.Value, to.Value, ct);
        if (!result.IsSuccess)
            return MapErrorToResponse(result.Error!);

        return Ok(result.Value);
    }

    // DRV-01: Get Driver by ID
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Policies.ViewLiveMap)]
    [ProducesResponseType(typeof(DriverResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await _driverService.GetByIdAsync(id, TenantId, ct);
        if (!result.IsSuccess)
            return MapErrorToResponse(result.Error!);

        return Ok(result.Value);
    }

    // DRV-01: Update Driver Details
    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.ManageVehiclesAndDrivers)]
    [EnableRateLimiting(AuthServiceExtensions.WriteRateLimitPolicy)]
    [ProducesResponseType(typeof(DriverResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateDriverRequest request,
        CancellationToken ct)
    {
        var result = await _driverService.UpdateAsync(id, TenantId, request, ActorId, ct);
        if (!result.IsSuccess)
            return MapErrorToResponse(result.Error!);

        return Ok(result.Value);
    }

    // DRV-01: Soft-Delete Driver (sets IsActive = false and Status = Unavailable)
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.ManageVehiclesAndDrivers)]
    [EnableRateLimiting(AuthServiceExtensions.WriteRateLimitPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var result = await _driverService.DeleteAsync(id, TenantId, ActorId, ct);
        if (!result.IsSuccess)
            return MapErrorToResponse(result.Error!);

        return NoContent();
    }

    // DRV-02: Change Operational Driver Status
    [HttpPatch("{id:guid}/status")]
    [Authorize(Policy = Policies.ManageVehiclesAndDrivers)]
    [EnableRateLimiting(AuthServiceExtensions.WriteRateLimitPolicy)]
    [ProducesResponseType(typeof(DriverResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ChangeStatus(
        Guid id,
        [FromBody] ChangeDriverStatusRequest request,
        CancellationToken ct)
    {
        var result = await _driverService.ChangeStatusAsync(id, TenantId, request, ActorId, ct);
        if (!result.IsSuccess)
            return MapErrorToResponse(result.Error!);

        return Ok(result.Value);
    }

    // Translates Application/Domain Result failures into standard HTTP status codes
    private IActionResult MapErrorToResponse(string error)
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

        if (error.Contains("already exists", StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Conflict / Duplicate Resource",
                Detail = error,
                Instance = HttpContext.Request.Path
            });
        }

        if (error.Contains("expired", StringComparison.OrdinalIgnoreCase))
        {
            return UnprocessableEntity(new ProblemDetails
            {
                Status = StatusCodes.Status422UnprocessableEntity,
                Title = "Unprocessable Entity / License Expired",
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
