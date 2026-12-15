using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Fleet.Shared.Auth.Extensions;
using Fleet.Shared.Auth.Filters;
using Fleet.VehicleService.Application.DTOs;
using Fleet.VehicleService.Application.Services;

namespace Fleet.VehicleService.Api.Controllers;

/// <summary>
/// Internal service-to-service endpoints (not exposed through the public API gateway).
/// Authenticated via X-Internal-Api-Key rather than user JWTs.
/// </summary>
[ApiController]
[Route("api/internal/vehicles")]
[Produces("application/json")]
[AllowAnonymous]
[InternalApiKey]
public class InternalVehiclesController : ControllerBase
{
    private readonly IVehicleAppService _vehicleService;

    public InternalVehiclesController(IVehicleAppService vehicleService)
    {
        _vehicleService = vehicleService;
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(VehicleResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var tenantId = HttpContext.ResolveInternalTenantId();
        var result = await _vehicleService.GetByIdAsync(id, tenantId, ct);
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
