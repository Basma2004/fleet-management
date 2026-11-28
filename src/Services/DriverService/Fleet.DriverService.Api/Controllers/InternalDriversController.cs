using Microsoft.AspNetCore.Mvc;
using Fleet.DriverService.Api.Filters;
using Fleet.DriverService.Application.DTOs;
using Fleet.DriverService.Application.Services;
using Fleet.Shared.Auth;

namespace Fleet.DriverService.Api.Controllers;

/// <summary>
/// Internal service-to-service endpoints (not exposed through the public API gateway).
/// Consumed by Trip Service in Phase 5 during driver assignment.
/// </summary>
[ApiController]
[Route("api/internal/drivers")]
[Produces("application/json")]
[InternalApiKey]
public class InternalDriversController : ControllerBase
{
    private readonly IDriverAppService _driverService;
    private readonly ICurrentUser _currentUser;

    public InternalDriversController(
        IDriverAppService driverService,
        ICurrentUser currentUser)
    {
        _driverService = driverService;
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

    // Internal availability check for Trip Service (Phase 5)
    [HttpGet("{id:guid}/availability")]
    [ProducesResponseType(typeof(DriverAvailabilityCheckResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CheckAvailability(Guid id, CancellationToken ct)
    {
        var result = await _driverService.CheckAvailabilityAsync(id, TenantId, ct);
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
}
