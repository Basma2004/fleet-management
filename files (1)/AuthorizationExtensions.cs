using Fleet.Shared.Auth;
using Microsoft.AspNetCore.Authorization;

namespace Fleet.VehicleService.Api.Security;

/// <summary>Policy names used by [Authorize(Policy = ...)] on controller actions.</summary>
public static class ApiPolicies
{
    public const string Read = "vehicles.read";       // GET endpoints
    public const string Operate = "vehicles.operate"; // odometer + maintenance records
    public const string Write = "vehicles.write";     // create / update vehicle
    public const string Admin = "vehicles.admin";     // delete vehicle, bind/unbind IoT device
}

/// <summary>
/// Role names expected in the JWT role claim. ADJUST to match the roles your auth service really issues.
/// </summary>
public static class ApiRoles
{
    public const string Admin = "FleetAdmin";
    public const string Manager = "FleetManager";
    public const string Operator = "FleetOperator";
    public const string Viewer = "FleetViewer";
}

/// <summary>The caller must carry a valid (non-empty GUID) tenant AND a user id.</summary>
public sealed class TenantRequirement : IAuthorizationRequirement { }

public sealed class TenantRequirementHandler : AuthorizationHandler<TenantRequirement>
{
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<TenantRequirementHandler> _logger;

    public TenantRequirementHandler(ICurrentUser currentUser, ILogger<TenantRequirementHandler> logger)
    {
        _currentUser = currentUser;
        _logger = logger;
    }

    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, TenantRequirement requirement)
    {
        var tenantOk = Guid.TryParse(_currentUser.TenantId, out var tenantId) && tenantId != Guid.Empty;
        var userOk = !string.IsNullOrWhiteSpace(_currentUser.UserId);

        if (context.User.Identity?.IsAuthenticated == true && tenantOk && userOk)
            context.Succeed(requirement);
        else if (context.User.Identity?.IsAuthenticated == true)
            _logger.LogWarning("Authenticated token rejected: missing/invalid tenant or user claim.");

        return Task.CompletedTask;
    }
}

public static class AuthorizationExtensions
{
    public static IServiceCollection AddFleetAuthorization(this IServiceCollection services)
    {
        // Scoped because ICurrentUser is scoped
        services.AddScoped<IAuthorizationHandler, TenantRequirementHandler>();

        services.AddAuthorizationBuilder()
            // Default policy: used by MapControllers().RequireAuthorization() as a safety net
            .SetDefaultPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new TenantRequirement())
                .Build())
            .AddPolicy(ApiPolicies.Read, p => p
                .RequireAuthenticatedUser()
                .AddRequirements(new TenantRequirement())
                .RequireRole(ApiRoles.Viewer, ApiRoles.Operator, ApiRoles.Manager, ApiRoles.Admin))
            .AddPolicy(ApiPolicies.Operate, p => p
                .RequireAuthenticatedUser()
                .AddRequirements(new TenantRequirement())
                .RequireRole(ApiRoles.Operator, ApiRoles.Manager, ApiRoles.Admin))
            .AddPolicy(ApiPolicies.Write, p => p
                .RequireAuthenticatedUser()
                .AddRequirements(new TenantRequirement())
                .RequireRole(ApiRoles.Manager, ApiRoles.Admin))
            .AddPolicy(ApiPolicies.Admin, p => p
                .RequireAuthenticatedUser()
                .AddRequirements(new TenantRequirement())
                .RequireRole(ApiRoles.Admin));

        return services;
    }
}
