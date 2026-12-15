using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

namespace Fleet.Shared.Auth.Extensions;

/// <summary>
/// Resolves tenant identity safely from verified JWT claims.
/// Client-supplied X-Tenant-ID headers are only honored for explicitly authenticated internal endpoints
/// or local Development convenience when no JWT tenant claim is present.
/// </summary>
public static class TenantResolutionExtensions
{
    public const string TenantHeaderName = "X-Tenant-ID";

    public static Guid ResolveRequiredTenantId(
        this HttpContext httpContext,
        ICurrentUser currentUser,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(currentUser);
        ArgumentNullException.ThrowIfNull(environment);

        if (Guid.TryParse(currentUser.TenantId, out var claimTenantId) && claimTenantId != Guid.Empty)
        {
            return claimTenantId;
        }

        if (environment.IsDevelopment() &&
            httpContext.Request.Headers.TryGetValue(TenantHeaderName, out var headerVal) &&
            Guid.TryParse(headerVal.FirstOrDefault(), out var headerTenantId) &&
            headerTenantId != Guid.Empty)
        {
            return headerTenantId;
        }

        throw new UnauthorizedAccessException("A valid tenant_id claim is required.");
    }

    public static Guid ResolveInternalTenantId(this HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        if (httpContext.Request.Headers.TryGetValue(TenantHeaderName, out var headerVal) &&
            Guid.TryParse(headerVal.FirstOrDefault(), out var headerTenantId) &&
            headerTenantId != Guid.Empty)
        {
            return headerTenantId;
        }

        throw new UnauthorizedAccessException("A valid X-Tenant-ID header is required for internal requests.");
    }
}
