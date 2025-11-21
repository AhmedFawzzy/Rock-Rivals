using Rock_Rivals_BackEnd.Models.Logging;
using Rock_Rivals_BackEnd.Services.Interfaces;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using LogLevel = Rock_Rivals_BackEnd.Models.Logging.LogLevel;

namespace Rock_Rivals_BackEnd.Services;

/// <summary>
/// Comprehensive application logger that logs everything to GameLogs folder
/// </summary>
public class ApplicationLogger : IApplicationLogger
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<ApplicationLogger> _logger;
    private readonly string _logsDirectory;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly SemaphoreSlim _fileLock = new(1, 1);
    private readonly ConcurrentDictionary<string, Stopwatch> _methodTimers = new();
    private static readonly AsyncLocal<string?> _correlationId = new();

    public ApplicationLogger(IConfiguration configuration, ILogger<ApplicationLogger> logger)
    {
        _configuration = configuration;
        _logger = logger;

        // Use GameLogs folder at project root (one level up from BackEnd)
        var currentDir = Directory.GetCurrentDirectory();
        var projectRoot = currentDir.Contains("Rock Rivals BackEnd") 
            ? Directory.GetParent(currentDir)?.FullName ?? currentDir
            : currentDir;
        _logsDirectory = Path.Combine(projectRoot, "GameLogs");
        Directory.CreateDirectory(_logsDirectory);

        // Configure JSON serialization
        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = false, // Single line for file logging
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new JsonStringEnumConverter() },
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            MaxDepth = 10 // Prevent circular references
        };
    }

    public void LogMethodEntry(string category, string className, string methodName, Dictionary<string, object?>? parameters = null, string? correlationId = null)
    {
        try
        {
            var logEntry = new ApplicationLogEntry
            {
                Category = category,
                Level = LogLevel.Debug,
                CorrelationId = correlationId ?? GetCurrentCorrelationId() ?? GenerateCorrelationId(),
                MethodName = methodName,
                ClassName = className,
                EventName = "MethodEntry",
                Message = $"Entering {className}.{methodName}",
                InputParameters = parameters,
                Timestamp = DateTime.UtcNow
            };

            // Start timer for this method
            var timerKey = $"{className}.{methodName}.{logEntry.CorrelationId}";
            _methodTimers[timerKey] = Stopwatch.StartNew();

            WriteLogEntry(logEntry);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging method entry for {Category}.{ClassName}.{MethodName}", category, className, methodName);
        }
    }

    public void LogMethodExit(string category, string className, string methodName, object? returnValue = null, double? executionTimeMs = null, string? correlationId = null)
    {
        try
        {
            var corrId = correlationId ?? GetCurrentCorrelationId();
            var timerKey = $"{className}.{methodName}.{corrId}";
            
            double? actualExecutionTime = executionTimeMs;
            if (!actualExecutionTime.HasValue && _methodTimers.TryRemove(timerKey, out var timer))
            {
                timer.Stop();
                actualExecutionTime = timer.Elapsed.TotalMilliseconds;
            }

            var logEntry = new ApplicationLogEntry
            {
                Category = category,
                Level = LogLevel.Debug,
                CorrelationId = corrId ?? GenerateCorrelationId(),
                MethodName = methodName,
                ClassName = className,
                EventName = "MethodExit",
                Message = $"Exiting {className}.{methodName}",
                ReturnValue = returnValue,
                ExecutionTimeMs = actualExecutionTime,
                Timestamp = DateTime.UtcNow
            };

            WriteLogEntry(logEntry);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging method exit for {Category}.{ClassName}.{MethodName}", category, className, methodName);
        }
    }

    public void LogInformation(string category, string message, Dictionary<string, object?>? metadata = null, string? correlationId = null)
    {
        try
        {
            var logEntry = new ApplicationLogEntry
            {
                Category = category,
                Level = LogLevel.Information,
                CorrelationId = correlationId ?? GetCurrentCorrelationId() ?? GenerateCorrelationId(),
                Message = message,
                Metadata = metadata,
                Timestamp = DateTime.UtcNow
            };

            WriteLogEntry(logEntry);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging information for {Category}", category);
        }
    }

    public void LogWarning(string category, string message, Dictionary<string, object?>? metadata = null, string? correlationId = null)
    {
        try
        {
            var logEntry = new ApplicationLogEntry
            {
                Category = category,
                Level = LogLevel.Warning,
                CorrelationId = correlationId ?? GetCurrentCorrelationId() ?? GenerateCorrelationId(),
                Message = message,
                Metadata = metadata,
                Timestamp = DateTime.UtcNow
            };

            WriteLogEntry(logEntry);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging warning for {Category}", category);
        }
    }

    public void LogError(string category, string message, Exception? exception = null, Dictionary<string, object?>? metadata = null, string? correlationId = null)
    {
        try
        {
            var logEntry = new ApplicationLogEntry
            {
                Category = category,
                Level = LogLevel.Error,
                CorrelationId = correlationId ?? GetCurrentCorrelationId() ?? GenerateCorrelationId(),
                Message = message,
                Exception = exception != null ? ConvertException(exception) : null,
                Metadata = metadata,
                Timestamp = DateTime.UtcNow
            };

            WriteLogEntry(logEntry);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging error for {Category}", category);
        }
    }

    public void LogDebug(string category, string message, Dictionary<string, object?>? metadata = null, string? correlationId = null)
    {
        try
        {
            var logEntry = new ApplicationLogEntry
            {
                Category = category,
                Level = LogLevel.Debug,
                CorrelationId = correlationId ?? GetCurrentCorrelationId() ?? GenerateCorrelationId(),
                Message = message,
                Metadata = metadata,
                Timestamp = DateTime.UtcNow
            };

            WriteLogEntry(logEntry);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging debug for {Category}", category);
        }
    }

    public void LogSignalRIncoming(string connectionId, string methodName, object[]? arguments, string? userId = null, string? correlationId = null)
    {
        try
        {
            var logEntry = new ApplicationLogEntry
            {
                Category = "SignalR",
                Level = LogLevel.Information,
                CorrelationId = correlationId ?? GetCurrentCorrelationId() ?? GenerateCorrelationId(),
                EventName = "IncomingMessage",
                Message = $"SignalR incoming: {methodName}",
                SignalR = new SignalRLogInfo
                {
                    ConnectionId = connectionId,
                    UserId = userId,
                    MethodName = methodName,
                    Arguments = arguments,
                    EventType = "Incoming"
                },
                Timestamp = DateTime.UtcNow
            };

            WriteLogEntry(logEntry);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging SignalR incoming message");
        }
    }

    public void LogSignalROutgoing(string connectionId, string methodName, object? returnValue, string? groupName = null, string? correlationId = null)
    {
        try
        {
            var logEntry = new ApplicationLogEntry
            {
                Category = "SignalR",
                Level = LogLevel.Information,
                CorrelationId = correlationId ?? GetCurrentCorrelationId() ?? GenerateCorrelationId(),
                EventName = "OutgoingMessage",
                Message = $"SignalR outgoing: {methodName}",
                SignalR = new SignalRLogInfo
                {
                    ConnectionId = connectionId,
                    MethodName = methodName,
                    ReturnValue = returnValue,
                    GroupName = groupName,
                    EventType = "Outgoing"
                },
                Timestamp = DateTime.UtcNow
            };

            WriteLogEntry(logEntry);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging SignalR outgoing message");
        }
    }

    public void LogSignalRConnection(string connectionId, string? userId = null, string? correlationId = null)
    {
        try
        {
            var logEntry = new ApplicationLogEntry
            {
                Category = "SignalR",
                Level = LogLevel.Information,
                CorrelationId = correlationId ?? GetCurrentCorrelationId() ?? GenerateCorrelationId(),
                EventName = "Connection",
                Message = $"SignalR connection established: {connectionId}",
                SignalR = new SignalRLogInfo
                {
                    ConnectionId = connectionId,
                    UserId = userId,
                    EventType = "Connection"
                },
                Timestamp = DateTime.UtcNow
            };

            WriteLogEntry(logEntry);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging SignalR connection");
        }
    }

    public void LogSignalRDisconnection(string connectionId, Exception? exception = null, string? correlationId = null)
    {
        try
        {
            var logEntry = new ApplicationLogEntry
            {
                Category = "SignalR",
                Level = exception != null ? LogLevel.Error : LogLevel.Information,
                CorrelationId = correlationId ?? GetCurrentCorrelationId() ?? GenerateCorrelationId(),
                EventName = "Disconnection",
                Message = $"SignalR disconnection: {connectionId}",
                Exception = exception != null ? ConvertException(exception) : null,
                SignalR = new SignalRLogInfo
                {
                    ConnectionId = connectionId,
                    EventType = exception != null ? "Error" : "Disconnection"
                },
                Timestamp = DateTime.UtcNow
            };

            WriteLogEntry(logEntry);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging SignalR disconnection");
        }
    }

    public void LogHttpRequest(string category, string method, string path, string? queryString = null, Dictionary<string, string>? headers = null, string? correlationId = null)
    {
        try
        {
            var logEntry = new ApplicationLogEntry
            {
                Category = category,
                Level = LogLevel.Information,
                CorrelationId = correlationId ?? GetCurrentCorrelationId() ?? GenerateCorrelationId(),
                EventName = "HttpRequest",
                Message = $"{method} {path}",
                Http = new HttpLogInfo
                {
                    Method = method,
                    Path = path,
                    QueryString = queryString,
                    RequestHeaders = headers
                },
                Timestamp = DateTime.UtcNow
            };

            WriteLogEntry(logEntry);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging HTTP request");
        }
    }

    public void LogHttpResponse(string category, int statusCode, string? correlationId = null, Dictionary<string, string>? headers = null)
    {
        try
        {
            var logEntry = new ApplicationLogEntry
            {
                Category = category,
                Level = statusCode >= 400 ? LogLevel.Warning : LogLevel.Information,
                CorrelationId = correlationId ?? GetCurrentCorrelationId() ?? GenerateCorrelationId(),
                EventName = "HttpResponse",
                Message = $"HTTP {statusCode}",
                Http = new HttpLogInfo
                {
                    StatusCode = statusCode,
                    ResponseHeaders = headers
                },
                Timestamp = DateTime.UtcNow
            };

            WriteLogEntry(logEntry);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging HTTP response");
        }
    }

    public void LogStateChange(string category, string stateName, object? oldState = null, object? newState = null, string? correlationId = null)
    {
        try
        {
            var logEntry = new ApplicationLogEntry
            {
                Category = category,
                Level = LogLevel.Information,
                CorrelationId = correlationId ?? GetCurrentCorrelationId() ?? GenerateCorrelationId(),
                EventName = "StateChange",
                Message = $"State changed: {stateName}",
                Metadata = new Dictionary<string, object?>
                {
                    ["StateName"] = stateName,
                    ["OldState"] = oldState,
                    ["NewState"] = newState
                },
                Timestamp = DateTime.UtcNow
            };

            WriteLogEntry(logEntry);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging state change");
        }
    }

    public void LogBranchDecision(string category, string decisionPoint, string decision, object? context = null, string? correlationId = null)
    {
        try
        {
            var logEntry = new ApplicationLogEntry
            {
                Category = category,
                Level = LogLevel.Debug,
                CorrelationId = correlationId ?? GetCurrentCorrelationId() ?? GenerateCorrelationId(),
                EventName = "BranchDecision",
                Message = $"Decision at {decisionPoint}: {decision}",
                Metadata = new Dictionary<string, object?>
                {
                    ["DecisionPoint"] = decisionPoint,
                    ["Decision"] = decision,
                    ["Context"] = context
                },
                Timestamp = DateTime.UtcNow
            };

            WriteLogEntry(logEntry);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging branch decision");
        }
    }

    public string GenerateCorrelationId()
    {
        return Guid.NewGuid().ToString();
    }

    public string? GetCurrentCorrelationId()
    {
        return _correlationId.Value;
    }

    public void SetCorrelationId(string correlationId)
    {
        _correlationId.Value = correlationId;
    }

    private ExceptionInfo ConvertException(Exception exception)
    {
        return new ExceptionInfo
        {
            Type = exception.GetType().FullName ?? exception.GetType().Name,
            Message = exception.Message,
            StackTrace = exception.StackTrace,
            Source = exception.Source,
            InnerException = exception.InnerException != null ? ConvertException(exception.InnerException) : null
        };
    }

    private void WriteLogEntry(ApplicationLogEntry logEntry)
    {
        // Fire and forget - don't block execution
        _ = Task.Run(async () =>
        {
            await _fileLock.WaitAsync();
            try
            {
                var logFile = GetLogFilePath();
                var logLine = JsonSerializer.Serialize(logEntry, _jsonOptions);
                await File.AppendAllTextAsync(logFile, logLine + Environment.NewLine);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error writing log entry to file");
            }
            finally
            {
                _fileLock.Release();
            }
        });
    }

    private string GetLogFilePath()
    {
        var date = DateTime.UtcNow.ToString("yyyy-MM-dd");
        var fileName = $"application_{date}.json";
        return Path.Combine(_logsDirectory, fileName);
    }
}

