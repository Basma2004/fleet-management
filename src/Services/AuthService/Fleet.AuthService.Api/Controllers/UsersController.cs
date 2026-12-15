using Fleet.AuthService.Application.DTOs;
using Fleet.AuthService.Application.Services;
using Fleet.Shared.Auth;
using Fleet.Shared.Auth.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Fleet.AuthService.Api.Controllers;

[ApiController]
[Route("api/v1/users")]
[Produces("application/json")]
[Authorize(Policy = Policies.RequireCompanyAdmin)]
public sealed class UsersController : ControllerBase
{
    private readonly UserManagementAppService _userService;
    private readonly ICurrentUser _currentUser;
    private readonly IHostEnvironment _environment;

    public UsersController(
        UserManagementAppService userService,
        ICurrentUser currentUser,
        IHostEnvironment environment)
    {
        _userService = userService;
        _currentUser = currentUser;
        _environment = environment;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<AuthUserDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var tenantId = HttpContext.ResolveRequiredTenantId(_currentUser, _environment);
        var users = await _userService.ListUsersAsync(tenantId, ct);
        return Ok(users);
    }

    [HttpPost("invite")]
    [EnableRateLimiting(AuthServiceExtensions.WriteRateLimitPolicy)]
    [ProducesResponseType(typeof(InviteUserResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Invite([FromBody] InviteUserRequest request, CancellationToken ct)
    {
        var tenantId = HttpContext.ResolveRequiredTenantId(_currentUser, _environment);
        var actor = _currentUser.Email ?? _currentUser.UserId ?? "unknown";
        var isSysAdmin = _currentUser.IsInRole(Roles.SystemAdmin);
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();

        var outcome = await _userService.InviteUserAsync(tenantId, actor, isSysAdmin, request, ip, ct);
        if (!outcome.IsSuccess)
            return ToProblem(outcome.StatusCode, outcome.ErrorCode, outcome.ErrorMessage);

        return StatusCode(StatusCodes.Status201Created, outcome.Value);
    }

    [HttpPatch("{id:guid}")]
    [EnableRateLimiting(AuthServiceExtensions.WriteRateLimitPolicy)]
    [ProducesResponseType(typeof(AuthUserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateUserRequest request, CancellationToken ct)
    {
        var tenantId = HttpContext.ResolveRequiredTenantId(_currentUser, _environment);
        var actorUserId = Guid.TryParse(_currentUser.UserId, out var parsed) ? parsed : Guid.Empty;
        var actor = _currentUser.Email ?? _currentUser.UserId ?? "unknown";
        var isSysAdmin = _currentUser.IsInRole(Roles.SystemAdmin);
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();

        var outcome = await _userService.UpdateUserAsync(tenantId, actorUserId, actor, isSysAdmin, id, request, ip, ct);
        if (!outcome.IsSuccess)
            return ToProblem(outcome.StatusCode, outcome.ErrorCode, outcome.ErrorMessage);

        return Ok(outcome.Value);
    }

    private ObjectResult ToProblem(int statusCode, string? code, string? detail) =>
        StatusCode(statusCode, new ProblemDetails
        {
            Status = statusCode,
            Title = code ?? "Request Failed",
            Detail = detail ?? "Unable to process request.",
            Instance = HttpContext.Request.Path
        });
}
