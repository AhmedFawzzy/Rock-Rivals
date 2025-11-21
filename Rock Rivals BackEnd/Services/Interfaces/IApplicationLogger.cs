namespace Rock_Rivals_BackEnd.Services.Interfaces;

/// <summary>
/// Comprehensive application logger interface for all components
/// </summary>
public interface IApplicationLogger
{
    /// <summary>
    /// Log method entry
    /// </summary>
    void LogMethodEntry(string category, string className, string methodName, Dictionary<string, object?>? parameters = null, string? correlationId = null);

    /// <summary>
    /// Log method exit
    /// </summary>
    void LogMethodExit(string category, string className, string methodName, object? returnValue = null, double? executionTimeMs = null, string? correlationId = null);

    /// <summary>
    /// Log information
    /// </summary>
    void LogInformation(string category, string message, Dictionary<string, object?>? metadata = null, string? correlationId = null);

    /// <summary>
    /// Log warning
    /// </summary>
    void LogWarning(string category, string message, Dictionary<string, object?>? metadata = null, string? correlationId = null);

    /// <summary>
    /// Log error
    /// </summary>
    void LogError(string category, string message, Exception? exception = null, Dictionary<string, object?>? metadata = null, string? correlationId = null);

    /// <summary>
    /// Log debug
    /// </summary>
    void LogDebug(string category, string message, Dictionary<string, object?>? metadata = null, string? correlationId = null);

    /// <summary>
    /// Log SignalR incoming message
    /// </summary>
    void LogSignalRIncoming(string connectionId, string methodName, object[]? arguments, string? userId = null, string? correlationId = null);

    /// <summary>
    /// Log SignalR outgoing message
    /// </summary>
    void LogSignalROutgoing(string connectionId, string methodName, object? returnValue, string? groupName = null, string? correlationId = null);

    /// <summary>
    /// Log SignalR connection
    /// </summary>
    void LogSignalRConnection(string connectionId, string? userId = null, string? correlationId = null);

    /// <summary>
    /// Log SignalR disconnection
    /// </summary>
    void LogSignalRDisconnection(string connectionId, Exception? exception = null, string? correlationId = null);

    /// <summary>
    /// Log HTTP request
    /// </summary>
    void LogHttpRequest(string category, string method, string path, string? queryString = null, Dictionary<string, string>? headers = null, string? correlationId = null);

    /// <summary>
    /// Log HTTP response
    /// </summary>
    void LogHttpResponse(string category, int statusCode, string? correlationId = null, Dictionary<string, string>? headers = null);

    /// <summary>
    /// Log state change
    /// </summary>
    void LogStateChange(string category, string stateName, object? oldState = null, object? newState = null, string? correlationId = null);

    /// <summary>
    /// Log branch decision
    /// </summary>
    void LogBranchDecision(string category, string decisionPoint, string decision, object? context = null, string? correlationId = null);

    /// <summary>
    /// Generate a new correlation ID
    /// </summary>
    string GenerateCorrelationId();

    /// <summary>
    /// Get current correlation ID from async context
    /// </summary>
    string? GetCurrentCorrelationId();

    /// <summary>
    /// Set correlation ID in async context
    /// </summary>
    void SetCorrelationId(string correlationId);
}

