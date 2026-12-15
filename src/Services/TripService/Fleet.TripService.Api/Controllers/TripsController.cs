using Fleet.Shared.Auth;
using Fleet.Shared.Auth.Extensions;
using Fleet.Shared.Domain;
using Fleet.TripService.Application.DTOs;
using Fleet.TripService.Application.Services;
using Fleet.TripService.Domain.Enums;
using Fleet.TripService.Domain.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Fleet.TripService.Api.Controllers;

[ApiController]
[Route("api/v1/trips")]
[Produces("application/json")]
[Authorize]
public class TripsController : ControllerBase
{
    private readonly ITripAppService _tripService;
    private readonly ICurrentUser _currentUser;
    private readonly IHostEnvironment _environment;

    public TripsController(
        ITripAppService tripService,
        ICurrentUser currentUser,
        IHostEnvironment environment)
    {
        _tripService = tripService;
        _currentUser = currentUser;
        _environment = environment;
    }

    private Guid TenantId => HttpContext.ResolveRequiredTenantId(_currentUser, _environment);

    private string ActorId => _currentUser.UserId ?? "system";

    // TRP-01: Create scheduled trip
    [HttpPost]
    [Authorize(Policy = Policies.ManageVehiclesAndDrivers)]
    [EnableRateLimiting(AuthServiceExtensions.WriteRateLimitPolicy)]
    [ProducesResponseType(typeof(TripResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(
        [FromBody] CreateTripRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        _ = idempotencyKey;

        var result = await _tripService.CreateAsync(TenantId, request, ActorId, ct);
        if (!result.IsSuccess)
            return MapError(result.Error!);

        return CreatedAtAction(nameof(GetById), new { id = result.Value.Id }, result.Value);
    }

    // List trips (paginated & filtered by status, tripType, driverId, vehicleId, date range)
    [HttpGet]
    [Authorize(Policy = Policies.ViewLiveMap)]
    [ProducesResponseType(typeof(PagedResult<TripResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] TripStatus? status,
        [FromQuery] TripType? tripType,
        [FromQuery] Guid? driverId,
        [FromQuery] Guid? vehicleId,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        var filter = new TripFilter(status, tripType, driverId, vehicleId, from, to);
        var pagination = new PaginationParams { Page = page, PageSize = pageSize };

        var result = await _tripService.GetAllAsync(TenantId, filter, pagination, ct);
        return Ok(result.Value);
    }

    // TRP-07: Check schedule conflicts for a driver
    [HttpGet("conflicts")]
    [Authorize(Policy = Policies.ViewLiveMap)]
    [ProducesResponseType(typeof(IReadOnlyList<TripConflictResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetConflicts(
        [FromQuery] Guid? driverId,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        CancellationToken ct = default)
    {
        if (!driverId.HasValue || !from.HasValue || !to.HasValue)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Bad Request / Validation Failure",
                Detail = "Query parameters 'driverId', 'from', and 'to' (ISO 8601) are required.",
                Instance = HttpContext.Request.Path
            });
        }

        var result = await _tripService.GetConflictsAsync(driverId.Value, from.Value, to.Value, TenantId, ct);
        if (!result.IsSuccess)
            return MapError(result.Error!);

        return Ok(result.Value);
    }

    // Get trip by ID
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Policies.ViewLiveMap)]
    [ProducesResponseType(typeof(TripResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await _tripService.GetByIdAsync(id, TenantId, ct);
        if (!result.IsSuccess)
            return MapError(result.Error!);

        return Ok(result.Value);
    }

    // TRP-02: Assign driver
    [HttpPost("{id:guid}/assign-driver")]
    [Authorize(Policy = Policies.ManageVehiclesAndDrivers)]
    [EnableRateLimiting(AuthServiceExtensions.WriteRateLimitPolicy)]
    [ProducesResponseType(typeof(TripResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AssignDriver(
        Guid id,
        [FromBody] AssignDriverRequest request,
        CancellationToken ct)
    {
        var result = await _tripService.AssignDriverAsync(id, TenantId, request, ActorId, ct);
        if (!result.IsSuccess)
            return MapError(result.Error!);

        return Ok(result.Value);
    }

    // TRP-03: Assign vehicle
    [HttpPost("{id:guid}/assign-vehicle")]
    [Authorize(Policy = Policies.ManageVehiclesAndDrivers)]
    [EnableRateLimiting(AuthServiceExtensions.WriteRateLimitPolicy)]
    [ProducesResponseType(typeof(TripResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AssignVehicle(
        Guid id,
        [FromBody] AssignVehicleRequest request,
        CancellationToken ct)
    {
        var result = await _tripService.AssignVehicleAsync(id, TenantId, request, ActorId, ct);
        if (!result.IsSuccess)
            return MapError(result.Error!);

        return Ok(result.Value);
    }

    // TRP-04: Start trip manually
    [HttpPost("{id:guid}/start")]
    [Authorize(Policy = Policies.ManageVehiclesAndDrivers)]
    [EnableRateLimiting(AuthServiceExtensions.WriteRateLimitPolicy)]
    [ProducesResponseType(typeof(TripResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Start(Guid id, CancellationToken ct)
    {
        var result = await _tripService.StartAsync(id, TenantId, ActorId, ct);
        if (!result.IsSuccess)
            return MapError(result.Error!);

        return Ok(result.Value);
    }

    // TRP-04: Complete trip manually
    [HttpPost("{id:guid}/complete")]
    [Authorize(Policy = Policies.ManageVehiclesAndDrivers)]
    [EnableRateLimiting(AuthServiceExtensions.WriteRateLimitPolicy)]
    [ProducesResponseType(typeof(TripResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Complete(
        Guid id,
        [FromBody] CompleteTripRequest? request,
        CancellationToken ct)
    {
        var result = await _tripService.CompleteAsync(id, TenantId, request, ActorId, ct);
        if (!result.IsSuccess)
            return MapError(result.Error!);

        return Ok(result.Value);
    }

    // TRP-04: Cancel trip
    [HttpPost("{id:guid}/cancel")]
    [Authorize(Policy = Policies.ManageVehiclesAndDrivers)]
    [EnableRateLimiting(AuthServiceExtensions.WriteRateLimitPolicy)]
    [ProducesResponseType(typeof(TripResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Cancel(
        Guid id,
        [FromBody] CancelTripRequest? request,
        CancellationToken ct)
    {
        var result = await _tripService.CancelAsync(id, TenantId, request, ActorId, ct);
        if (!result.IsSuccess)
            return MapError(result.Error!);

        return Ok(result.Value);
    }

    // TRP-05: Suggest ranked drivers by proximity & 24h workload
    [HttpGet("{id:guid}/suggest-drivers")]
    [Authorize(Policy = Policies.ManageVehiclesAndDrivers)]
    [ProducesResponseType(typeof(IReadOnlyList<DriverSuggestionResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SuggestDrivers(Guid id, CancellationToken ct)
    {
        var result = await _tripService.SuggestDriversAsync(id, TenantId, ct);
        if (!result.IsSuccess)
            return MapError(result.Error!);

        return Ok(result.Value);
    }

    private IActionResult MapError(string error)
    {
        if (error.Contains("Conflict", StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Conflict",
                Detail = error,
                Instance = HttpContext.Request.Path
            });
        }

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
