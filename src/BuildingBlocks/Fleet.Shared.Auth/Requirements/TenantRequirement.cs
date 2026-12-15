using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;

namespace Fleet.Shared.Auth.Requirements;

/// <summary>
/// Requires the authenticated caller to carry a valid non-empty GUID tenant claim and a non-empty user ID.
/// </summary>
public sealed class TenantRequirement : IAuthorizationRequirement
{
}

public sealed class TenantRequirementHandler : AuthorizationHandler<TenantRequirement>
{
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<TenantRequirementHandler> _logger;

    public TenantRequirementHandler(
        ICurrentUser currentUser,
        ILogger<TenantRequirementHandler> logger)
    {
        _currentUser = currentUser;
        _logger = logger;
    }

    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        TenantRequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(requirement);

        var isAuthenticated = context.User.Identity?.IsAuthenticated == true;
        var hasValidTenant = Guid.TryParse(_currentUser.TenantId, out var tenantId) && tenantId != Guid.Empty;
        var hasUserId = !string.IsNullOrWhiteSpace(_currentUser.UserId);

        if (isAuthenticated && hasValidTenant && hasUserId)
        {
            context.Succeed(requirement);
        }
        else if (isAuthenticated)
        {
            _logger.LogWarning("Authenticated JWT rejected: missing or invalid tenant_id or sub claim.");
        }

        return Task.CompletedTask;
    }
}
