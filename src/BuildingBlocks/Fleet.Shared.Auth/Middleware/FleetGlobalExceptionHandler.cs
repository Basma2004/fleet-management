using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Fleet.Shared.Auth.Middleware;

/// <summary>
/// Hardened RFC 7807 global exception handler that prevents leaking stack traces,
/// internal exception messages, or database errors to clients.
/// </summary>
public sealed class FleetGlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<FleetGlobalExceptionHandler> _logger;

    public FleetGlobalExceptionHandler(ILogger<FleetGlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);

        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            _logger.LogInformation("Request cancelled by client: {Method} {Path}",
                httpContext.Request.Method, httpContext.Request.Path.Value);
            httpContext.Response.StatusCode = 499;
            return true;
        }

        int status;
        string title;
        string detail;

        switch (exception)
        {
            case BadHttpRequestException bad:
                status = bad.StatusCode;
                title = status == StatusCodes.Status413PayloadTooLarge ? "Payload Too Large" : "Bad Request";
                detail = status == StatusCodes.Status413PayloadTooLarge
                    ? "The request body exceeds the allowed size."
                    : "The request could not be processed.";
                _logger.LogWarning("Bad HTTP request ({Status}) on {Method} {Path}",
                    status, httpContext.Request.Method, httpContext.Request.Path.Value);
                break;

            case UnauthorizedAccessException:
                status = StatusCodes.Status403Forbidden;
                title = "Forbidden";
                detail = "You do not have access to this resource.";
                _logger.LogWarning("Unauthorized access blocked on {Method} {Path}",
                    httpContext.Request.Method, httpContext.Request.Path.Value);
                break;

            default:
                status = StatusCodes.Status500InternalServerError;
                title = "An unexpected error occurred";
                detail = "An internal server error occurred. Please contact support with your trace ID.";
                _logger.LogError(exception, "Unhandled exception on {Method} {Path}",
                    httpContext.Request.Method, httpContext.Request.Path.Value);
                break;
        }

        var problemDetails = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path
        };
        problemDetails.Extensions["traceId"] = Activity.Current?.TraceId.ToString() ?? httpContext.TraceIdentifier;

        httpContext.Response.StatusCode = status;
        await httpContext.Response.WriteAsJsonAsync(
            problemDetails,
            (JsonSerializerOptions?)null,
            "application/problem+json",
            cancellationToken);

        return true;
    }
}
