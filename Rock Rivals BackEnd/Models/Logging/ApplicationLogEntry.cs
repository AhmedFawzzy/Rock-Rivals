using System.Text.Json.Serialization;

namespace Rock_Rivals_BackEnd.Models.Logging;

/// <summary>
/// Comprehensive application log entry for all components
/// </summary>
public class ApplicationLogEntry
{
    [JsonPropertyName("logId")]
    public string LogId { get; set; } = Guid.NewGuid().ToString();

    [JsonPropertyName("timestamp")]
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    [JsonPropertyName("category")]
    public string Category { get; set; } = string.Empty;

    [JsonPropertyName("level")]
    public LogLevel Level { get; set; } = LogLevel.Information;

    [JsonPropertyName("correlationId")]
    public string? CorrelationId { get; set; }

    [JsonPropertyName("eventName")]
    public string? EventName { get; set; }

    [JsonPropertyName("methodName")]
    public string? MethodName { get; set; }

    [JsonPropertyName("className")]
    public string? ClassName { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("inputParameters")]
    public Dictionary<string, object?>? InputParameters { get; set; }

    [JsonPropertyName("output")]
    public object? Output { get; set; }

    [JsonPropertyName("returnValue")]
    public object? ReturnValue { get; set; }

    [JsonPropertyName("exception")]
    public ExceptionInfo? Exception { get; set; }

    [JsonPropertyName("executionTimeMs")]
    public double? ExecutionTimeMs { get; set; }

    [JsonPropertyName("metadata")]
    public Dictionary<string, object>? Metadata { get; set; }

    [JsonPropertyName("signalR")]
    public SignalRLogInfo? SignalR { get; set; }

    [JsonPropertyName("http")]
    public HttpLogInfo? Http { get; set; }
}

public class ExceptionInfo
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;

    [JsonPropertyName("stackTrace")]
    public string? StackTrace { get; set; }

    [JsonPropertyName("innerException")]
    public ExceptionInfo? InnerException { get; set; }

    [JsonPropertyName("source")]
    public string? Source { get; set; }
}

public class SignalRLogInfo
{
    [JsonPropertyName("connectionId")]
    public string? ConnectionId { get; set; }

    [JsonPropertyName("userId")]
    public string? UserId { get; set; }

    [JsonPropertyName("methodName")]
    public string? MethodName { get; set; }

    [JsonPropertyName("arguments")]
    public object[]? Arguments { get; set; }

    [JsonPropertyName("returnValue")]
    public object? ReturnValue { get; set; }

    [JsonPropertyName("groupName")]
    public string? GroupName { get; set; }

    [JsonPropertyName("eventType")]
    public string? EventType { get; set; } // "Incoming", "Outgoing", "Connection", "Disconnection", "Error"
}

public class HttpLogInfo
{
    [JsonPropertyName("method")]
    public string? Method { get; set; }

    [JsonPropertyName("path")]
    public string? Path { get; set; }

    [JsonPropertyName("queryString")]
    public string? QueryString { get; set; }

    [JsonPropertyName("statusCode")]
    public int? StatusCode { get; set; }

    [JsonPropertyName("requestHeaders")]
    public Dictionary<string, string>? RequestHeaders { get; set; }

    [JsonPropertyName("responseHeaders")]
    public Dictionary<string, string>? ResponseHeaders { get; set; }
}

public enum LogLevel
{
    Trace = 0,
    Debug = 1,
    Information = 2,
    Warning = 3,
    Error = 4,
    Critical = 5,
    None = 6
}

