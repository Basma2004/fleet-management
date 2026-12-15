using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Fleet.Shared.Auth.Filters;

/// <summary>
/// Secures internal service-to-service endpoints by validating the X-Internal-Api-Key header
/// against configuration (InternalApi:ApiKey) using constant-time SHA-256 comparison.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class InternalApiKeyAttribute : Attribute, IAsyncActionFilter
{
    public const string HeaderName = "X-Internal-Api-Key";

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var configuration = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        var configuredKey = configuration["InternalApi:ApiKey"];

        if (string.IsNullOrWhiteSpace(configuredKey) ||
            !context.HttpContext.Request.Headers.TryGetValue(HeaderName, out var providedKey) ||
            !AreKeysEqual(configuredKey, providedKey.ToString()))
        {
            context.Result = new UnauthorizedObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Unauthorized",
                Detail = "Missing or invalid internal API key.",
                Instance = context.HttpContext.Request.Path
            });
            return;
        }

        await next();
    }

    private static bool AreKeysEqual(string expected, string provided)
    {
        var expectedHash = SHA256.HashData(Encoding.UTF8.GetBytes(expected));
        var providedHash = SHA256.HashData(Encoding.UTF8.GetBytes(provided));
        return CryptographicOperations.FixedTimeEquals(expectedHash, providedHash);
    }
}
