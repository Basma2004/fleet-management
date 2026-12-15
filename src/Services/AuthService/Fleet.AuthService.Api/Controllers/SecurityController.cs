using Fleet.AuthService.Application.DTOs;
using Fleet.AuthService.Application.Services;
using Fleet.Shared.Auth;
using Fleet.Shared.Auth.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Fleet.AuthService.Api.Controllers;

[ApiController]
[Route("api/v1/security")]
[Produces("application/json")]
[Authorize(Policy = Policies.RequireCompanyAdmin)]
public sealed class SecurityController : ControllerBase
{
    private readonly SecurityAuditAppService _securityService;
    private readonly ICurrentUser _currentUser;
    private readonly IHostEnvironment _environment;

    public SecurityController(
        SecurityAuditAppService securityService,
        ICurrentUser currentUser,
        IHostEnvironment environment)
    {
        _securityService = securityService;
        _currentUser = currentUser;
        _environment = environment;
    }

    [HttpGet("summary")]
    [ProducesResponseType(typeof(SecuritySummaryResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Summary(CancellationToken ct)
    {
        var tenantId = HttpContext.ResolveRequiredTenantId(_currentUser, _environment);
        var summary = await _securityService.GetSummaryAsync(tenantId, ct);
        return Ok(summary);
    }

    [HttpGet("events")]
    [ProducesResponseType(typeof(IReadOnlyList<SecurityEventDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Events([FromQuery] string? status = "all", [FromQuery] int limit = 100, CancellationToken ct = default)
    {
        var tenantId = HttpContext.ResolveRequiredTenantId(_currentUser, _environment);
        var onlyOpen = string.Equals(status, "open", StringComparison.OrdinalIgnoreCase);
        var events = await _securityService.ListEventsAsync(tenantId, onlyOpen, limit, ct);
        return Ok(events);
    }

    [HttpPatch("events/{id:guid}/resolve")]
    [EnableRateLimiting(AuthServiceExtensions.WriteRateLimitPolicy)]
    [ProducesResponseType(typeof(SecurityEventDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResolveEvent(Guid id, CancellationToken ct)
    {
        var tenantId = HttpContext.ResolveRequiredTenantId(_currentUser, _environment);
        var actor = _currentUser.Email ?? _currentUser.UserId ?? "unknown";
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();

        var outcome = await _securityService.ResolveEventAsync(tenantId, id, actor, ip, ct);
        if (!outcome.IsSuccess)
        {
            return StatusCode(outcome.StatusCode, new ProblemDetails
            {
                Status = outcome.StatusCode,
                Title = outcome.ErrorCode ?? "Not Found",
                Detail = outcome.ErrorMessage ?? "Security event not found.",
                Instance = HttpContext.Request.Path
            });
        }

        return Ok(outcome.Value);
    }

    [HttpGet("audit-logs")]
    [ProducesResponseType(typeof(IReadOnlyList<AuditLogDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> AuditLogs([FromQuery] int limit = 100, CancellationToken ct = default)
    {
        var tenantId = HttpContext.ResolveRequiredTenantId(_currentUser, _environment);
        var logs = await _securityService.ListAuditLogsAsync(tenantId, limit, ct);
        return Ok(logs);
    }

    [HttpGet("export")]
    [EnableRateLimiting(AuthServiceExtensions.WriteRateLimitPolicy)]
    public async Task<IActionResult> ExportSiem([FromQuery] string? format = "json", CancellationToken ct = default)
    {
        var tenantId = HttpContext.ResolveRequiredTenantId(_currentUser, _environment);
        var actor = _currentUser.Email ?? _currentUser.UserId ?? "unknown";
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();

        var (contentType, fileName, content) = await _securityService.ExportSiemAsync(tenantId, actor, format, ip, ct);
        return File(content, contentType, fileName);
    }
}
