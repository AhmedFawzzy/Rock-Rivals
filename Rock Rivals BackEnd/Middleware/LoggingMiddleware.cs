using Rock_Rivals_BackEnd.Services.Interfaces;
using System.Diagnostics;

namespace Rock_Rivals_BackEnd.Middleware;

/// <summary>
/// Middleware to log all HTTP requests and responses
/// </summary>
public class LoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IApplicationLogger _applicationLogger;

    public LoggingMiddleware(RequestDelegate next, IApplicationLogger applicationLogger)
    {
        _next = next;
        _applicationLogger = applicationLogger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = _applicationLogger.GenerateCorrelationId();
        _applicationLogger.SetCorrelationId(correlationId);

        // Add correlation ID to response headers
        context.Response.Headers["X-Correlation-Id"] = correlationId;

        var stopwatch = Stopwatch.StartNew();

        try
        {
            // Log incoming request
            var requestHeaders = context.Request.Headers
                .Where(h => !h.Key.StartsWith("Authorization")) // Don't log auth headers
                .ToDictionary(h => h.Key, h => string.Join(", ", h.Value));

            _applicationLogger.LogHttpRequest(
                "Http",
                context.Request.Method,
                context.Request.Path,
                context.Request.QueryString.ToString(),
                requestHeaders,
                correlationId
            );

            // Log important state changes
            _applicationLogger.LogStateChange(
                "Http",
                "RequestStarted",
                null,
                new { Path = context.Request.Path, Method = context.Request.Method },
                correlationId
            );

            await _next(context);

            stopwatch.Stop();

            // Log response
            var responseHeaders = context.Response.Headers
                .ToDictionary(h => h.Key, h => string.Join(", ", h.Value));

            _applicationLogger.LogHttpResponse(
                "Http",
                context.Response.StatusCode,
                correlationId,
                responseHeaders
            );

            _applicationLogger.LogStateChange(
                "Http",
                "RequestCompleted",
                new { Path = context.Request.Path, Method = context.Request.Method },
                new { StatusCode = context.Response.StatusCode, DurationMs = stopwatch.Elapsed.TotalMilliseconds },
                correlationId
            );
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _applicationLogger.LogError(
                "Http",
                $"Unhandled exception in {context.Request.Path}",
                ex,
                new Dictionary<string, object?>
                {
                    ["Path"] = context.Request.Path,
                    ["Method"] = context.Request.Method,
                    ["DurationMs"] = stopwatch.Elapsed.TotalMilliseconds
                },
                correlationId
            );
            throw;
        }
    }
}

