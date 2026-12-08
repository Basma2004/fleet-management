using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Fleet.DriverService.Api.Filters;

/// <summary>
/// Secures internal service-to-service endpoints by validating the X-Internal-Api-Key header
/// against configuration (InternalApi:ApiKey).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class InternalApiKeyAttribute : Attribute, IAsyncActionFilter
{
    private const string HeaderName = "X-Internal-Api-Key";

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
        // Hash both inputs so CryptographicOperations.FixedTimeEquals always compares fixed 32-byte buffers
        var expectedHash = SHA256.HashData(Encoding.UTF8.GetBytes(expected));
        var providedHash = SHA256.HashData(Encoding.UTF8.GetBytes(provided));
        return CryptographicOperations.FixedTimeEquals(expectedHash, providedHash);
    }
}
