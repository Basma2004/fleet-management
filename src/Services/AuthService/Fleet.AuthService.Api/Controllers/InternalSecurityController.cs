using Fleet.AuthService.Application.DTOs;
using Fleet.AuthService.Application.Services;
using Fleet.Shared.Auth.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fleet.AuthService.Api.Controllers;

[ApiController]
[Route("api/v1/internal/security")]
[AllowAnonymous]
[InternalApiKey]
public sealed class InternalSecurityController : ControllerBase
{
    private readonly SecurityAuditAppService _securityService;

    public InternalSecurityController(SecurityAuditAppService securityService) =>
        _securityService = securityService;

    [HttpPost("events")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> IngestEvent([FromBody] IngestSecurityEventRequest request, CancellationToken ct)
    {
        await _securityService.IngestInternalEventAsync(request, ct);
        return Accepted();
    }

    [HttpPost("audit-logs")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> IngestAudit([FromBody] IngestAuditLogRequest request, CancellationToken ct)
    {
        await _securityService.IngestInternalAuditAsync(request, ct);
        return Accepted();
    }
}
