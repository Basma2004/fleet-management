namespace Fleet.VehicleService.Api.Middleware;

/// <summary>
/// Adds defensive HTTP response headers to every response (this is a JSON API, so the policy is strict).
/// Swagger UI (Development only) is excluded from CSP/no-store because it needs inline scripts/styles.
/// </summary>
public sealed class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next) => _next = next;

    public Task InvokeAsync(HttpContext context)
    {
        var isSwagger = context.Request.Path.StartsWithSegments("/swagger");

        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;

            headers["X-Content-Type-Options"] = "nosniff";                 // no MIME sniffing
            headers["X-Frame-Options"] = "DENY";                           // no clickjacking
            headers["Referrer-Policy"] = "no-referrer";
            headers["Permissions-Policy"] = "geolocation=(), microphone=(), camera=()";

            if (!isSwagger)
            {
                headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
                headers["Cache-Control"] = "no-store";                     // tenant data must never be cached by proxies/browsers
                headers["Pragma"] = "no-cache";
            }

            return Task.CompletedTask;
        });

        return _next(context);
    }
}
