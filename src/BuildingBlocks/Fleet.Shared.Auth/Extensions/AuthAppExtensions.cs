using Fleet.Shared.Auth.Middleware;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Fleet.Shared.Auth.Extensions;

/// <summary>
/// Application builder extensions to activate the hardened security middleware pipeline.
/// </summary>
public static class AuthAppExtensions
{
    public static WebApplication UseFleetSecurityHeaders(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.UseMiddleware<SecurityHeadersMiddleware>();
        return app;
    }

    public static WebApplication UseFleetHstsAndHttps(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
            if (app.Configuration.GetValue<bool>("Security:EnforceHttpsRedirection"))
            {
                app.UseHttpsRedirection();
            }
        }

        return app;
    }

    public static WebApplication UseFleetAuth(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        if (AuthServiceExtensions.GetAllowedCorsOrigins(app.Configuration).Length > 0)
        {
            app.UseCors(AuthServiceExtensions.CorsPolicyName);
        }

        app.UseAuthentication();
        app.UseRateLimiter();
        app.UseAuthorization();
        return app;
    }
}
