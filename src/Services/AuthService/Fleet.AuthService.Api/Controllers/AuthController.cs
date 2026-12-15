using Fleet.AuthService.Application.DTOs;
using Fleet.AuthService.Application.Services;
using Fleet.Shared.Auth;
using Fleet.Shared.Auth.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Fleet.AuthService.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
[Produces("application/json")]
public sealed class AuthController : ControllerBase
{
    private readonly AuthAppService _authService;
    private readonly ICurrentUser _currentUser;
    private readonly IHostEnvironment _environment;

    public AuthController(
        AuthAppService authService,
        ICurrentUser currentUser,
        IHostEnvironment environment)
    {
        _authService = authService;
        _currentUser = currentUser;
        _environment = environment;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthServiceExtensions.AuthRateLimitPolicy)]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status423Locked)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var outcome = await _authService.LoginAsync(request, ClientIp(), ct);
        return ToActionResult(outcome);
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthServiceExtensions.AuthRateLimitPolicy)]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Refresh([FromBody] RefreshRequest request, CancellationToken ct)
    {
        var outcome = await _authService.RefreshAsync(request, ClientIp(), ct);
        return ToActionResult(outcome);
    }

    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest? request, CancellationToken ct)
    {
        var tenantId = HttpContext.ResolveRequiredTenantId(_currentUser, _environment);
        var actor = _currentUser.Email ?? _currentUser.UserId ?? "unknown";
        await _authService.LogoutAsync(request?.RefreshToken, tenantId, actor, ClientIp(), ct);
        return NoContent();
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthServiceExtensions.AuthRateLimitPolicy)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request, CancellationToken ct)
    {
        var devToken = await _authService.RequestPasswordResetAsync(request, ClientIp(), ct);
        // Never leak whether the email exists. Only return the token in Development for local testing.
        if (_environment.IsDevelopment() && !string.IsNullOrEmpty(devToken))
        {
            return Ok(new
            {
                message = "If the email is registered, a password reset link has been issued.",
                devResetToken = devToken
            });
        }

        return Ok(new { message = "If the email is registered, a password reset link has been issued." });
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthServiceExtensions.AuthRateLimitPolicy)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request, CancellationToken ct)
    {
        var outcome = await _authService.ResetPasswordAsync(request, ClientIp(), ct);
        if (!outcome.IsSuccess)
            return ToProblem(outcome.StatusCode, outcome.ErrorCode, outcome.ErrorMessage);

        return Ok(new { message = "Password updated. All previous sessions have been revoked." });
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(AuthUserDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var tenantId = HttpContext.ResolveRequiredTenantId(_currentUser, _environment);
        if (!Guid.TryParse(_currentUser.UserId, out var userId))
            return Unauthorized();

        var outcome = await _authService.GetProfileAsync(userId, tenantId, ct);
        return ToActionResult(outcome);
    }

    [HttpPost("mfa/setup")]
    [Authorize]
    [EnableRateLimiting(AuthServiceExtensions.WriteRateLimitPolicy)]
    [ProducesResponseType(typeof(MfaSetupResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> SetupMfa(CancellationToken ct)
    {
        var tenantId = HttpContext.ResolveRequiredTenantId(_currentUser, _environment);
        if (!Guid.TryParse(_currentUser.UserId, out var userId))
            return Unauthorized();

        var outcome = await _authService.SetupMfaAsync(userId, tenantId, ct);
        return ToActionResult(outcome);
    }

    [HttpPost("mfa/verify")]
    [Authorize]
    [EnableRateLimiting(AuthServiceExtensions.WriteRateLimitPolicy)]
    [ProducesResponseType(typeof(AuthUserDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> VerifyMfa([FromBody] MfaVerifyRequest request, CancellationToken ct)
    {
        var tenantId = HttpContext.ResolveRequiredTenantId(_currentUser, _environment);
        if (!Guid.TryParse(_currentUser.UserId, out var userId))
            return Unauthorized();

        var outcome = await _authService.VerifyAndEnableMfaAsync(userId, tenantId, request.Code, ClientIp(), ct);
        return ToActionResult(outcome);
    }

    [HttpPost("mfa/disable")]
    [Authorize]
    [EnableRateLimiting(AuthServiceExtensions.WriteRateLimitPolicy)]
    [ProducesResponseType(typeof(AuthUserDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> DisableMfa(CancellationToken ct)
    {
        var tenantId = HttpContext.ResolveRequiredTenantId(_currentUser, _environment);
        if (!Guid.TryParse(_currentUser.UserId, out var userId))
            return Unauthorized();

        var outcome = await _authService.DisableMfaAsync(userId, tenantId, ClientIp(), ct);
        return ToActionResult(outcome);
    }

    private string? ClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString();

    private ObjectResult ToActionResult<T>(ServiceOutcome<T> outcome)
    {
        if (outcome.IsSuccess)
            return StatusCode(outcome.StatusCode, outcome.Value);

        return ToProblem(outcome.StatusCode, outcome.ErrorCode, outcome.ErrorMessage);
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
