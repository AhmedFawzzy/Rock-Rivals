using Microsoft.AspNetCore.SignalR;
using Rock_Rivals_BackEnd.Services.Interfaces;

namespace Rock_Rivals_BackEnd.Filters;

/// <summary>
/// SignalR filter to log all hub method invocations
/// </summary>
public class SignalRLoggingFilter : IHubFilter
{
    private readonly IApplicationLogger _applicationLogger;

    public SignalRLoggingFilter(IApplicationLogger applicationLogger)
    {
        _applicationLogger = applicationLogger;
    }

    public async ValueTask<object?> InvokeMethodAsync(
        HubInvocationContext invocationContext,
        Func<HubInvocationContext, ValueTask<object?>> next)
    {
        var correlationId = _applicationLogger.GenerateCorrelationId();
        _applicationLogger.SetCorrelationId(correlationId);

        var hubName = invocationContext.Hub.GetType().Name;
        var methodName = invocationContext.HubMethodName;
        var connectionId = invocationContext.Context.ConnectionId;
        var userId = invocationContext.Context.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

        // Log incoming message
        var arguments = invocationContext.HubMethodArguments?.ToArray();
        _applicationLogger.LogSignalRIncoming(connectionId, methodName, arguments, userId, correlationId);

        // Log method entry
        var parameters = new Dictionary<string, object?>();
        if (arguments != null)
        {
            for (int i = 0; i < arguments.Length; i++)
            {
                parameters[$"arg{i}"] = arguments[i];
            }
        }

        _applicationLogger.LogMethodEntry("SignalR", hubName, methodName, parameters, correlationId);

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        object? result = null;
        Exception? exception = null;

        try
        {
            result = await next(invocationContext);
            stopwatch.Stop();

            // Log method exit
            _applicationLogger.LogMethodExit("SignalR", hubName, methodName, result, stopwatch.Elapsed.TotalMilliseconds, correlationId);

            // Log outgoing message if result is significant
            if (result != null)
            {
                _applicationLogger.LogSignalROutgoing(connectionId, methodName, result, null, correlationId);
            }

            return result;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            exception = ex;

            // Log error
            _applicationLogger.LogError(
                "SignalR",
                $"Exception in {hubName}.{methodName}",
                ex,
                parameters,
                correlationId
            );

            _applicationLogger.LogSignalRDisconnection(connectionId, ex, correlationId);

            throw;
        }
    }

    public Task OnConnectedAsync(HubLifetimeContext context, Func<HubLifetimeContext, Task> next)
    {
        var connectionId = context.Context.ConnectionId;
        var userId = context.Context.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        var correlationId = _applicationLogger.GenerateCorrelationId();
        _applicationLogger.SetCorrelationId(correlationId);

        _applicationLogger.LogSignalRConnection(connectionId, userId, correlationId);

        return next(context);
    }

    public Task OnDisconnectedAsync(
        HubLifetimeContext context,
        Exception? exception,
        Func<HubLifetimeContext, Exception?, Task> next)
    {
        var connectionId = context.Context.ConnectionId;
        var correlationId = _applicationLogger.GenerateCorrelationId();
        _applicationLogger.SetCorrelationId(correlationId);

        _applicationLogger.LogSignalRDisconnection(connectionId, exception, correlationId);

        return next(context, exception);
    }
}

