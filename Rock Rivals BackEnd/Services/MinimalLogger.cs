using Rock_Rivals_BackEnd.Services.Interfaces;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Rock_Rivals_BackEnd.Services;

/// <summary>
/// Minimal logger that outputs concise, single-line logs
/// Format: [timestamp] Class.Method | User: {id} | IN: {input} | OUT: {output} | Action: {description} | Took: {ms}ms
/// </summary>
public class MinimalLogger : IMinimalLogger
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<MinimalLogger> _logger;
    private readonly string _logsDirectory;
    private readonly bool _enabled;
    private readonly bool _logToConsole;
    private readonly bool _logToFile;
    private readonly SemaphoreSlim _fileLock = new(1, 1);
    private readonly JsonSerializerOptions _jsonOptions;

    public MinimalLogger(IConfiguration configuration, ILogger<MinimalLogger> logger)
    {
        _configuration = configuration;
        _logger = logger;

        // Read configuration
        _enabled = _configuration.GetValue<bool>("MinimalLogger:Enabled", true);
        _logToConsole = _configuration.GetValue<bool>("MinimalLogger:LogToConsole", true);
        _logToFile = _configuration.GetValue<bool>("MinimalLogger:LogToFile", true);
        
        // Use GameLogs folder
        var currentDir = Directory.GetCurrentDirectory();
        var projectRoot = currentDir.Contains("Rock Rivals BackEnd") 
            ? Directory.GetParent(currentDir)?.FullName ?? currentDir
            : currentDir;
        _logsDirectory = _configuration["MinimalLogger:Directory"] ?? Path.Combine(projectRoot, "GameLogs");
        Directory.CreateDirectory(_logsDirectory);

        // Configure compact JSON serialization
        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null, // Keep original property names
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            MaxDepth = 5 // Prevent deep nesting
        };
    }

    public void LogInfo(string className, string methodName, string? userId, object? input, object? output, string action, double executionTimeMs)
    {
        if (!_enabled) return;

        try
        {
            var timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff");
            var userPart = userId != null ? $"User: {userId}" : "User: anonymous";
            var inputJson = SerializeCompact(input);
            var outputJson = SerializeCompact(output);
            
            var logLine = $"[{timestamp}] {className}.{methodName} | {userPart} | IN: {inputJson} | OUT: {outputJson} | Action: {action} | Took: {executionTimeMs:F2}ms";

            WriteLog(logLine);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in MinimalLogger.LogInfo");
        }
    }

    public void LogError(string className, string methodName, string? userId, object? input, string error)
    {
        if (!_enabled) return;

        try
        {
            var timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff");
            var userPart = userId != null ? $"User: {userId}" : "User: anonymous";
            var inputJson = SerializeCompact(input);
            
            var logLine = $"[{timestamp}] {className}.{methodName} | {userPart} | ERROR: {error} | IN: {inputJson}";

            WriteLog(logLine);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in MinimalLogger.LogError");
        }
    }

    public void LogSimple(string className, string methodName, string? userId, string action, double? executionTimeMs = null)
    {
        if (!_enabled) return;

        try
        {
            var timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff");
            var userPart = userId != null ? $"User: {userId}" : "User: anonymous";
            var timePart = executionTimeMs.HasValue ? $" | Took: {executionTimeMs.Value:F2}ms" : "";
            
            var logLine = $"[{timestamp}] {className}.{methodName} | {userPart} | Action: {action}{timePart}";

            WriteLog(logLine);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in MinimalLogger.LogSimple");
        }
    }

    private string SerializeCompact(object? obj)
    {
        if (obj == null) return "{}";
        
        try
        {
            // If it's already a string, return it quoted
            if (obj is string str)
                return $"\"{str}\"";
            
            // For primitives, return as-is
            if (obj.GetType().IsPrimitive || obj is decimal)
                return obj.ToString() ?? "null";
            
            // For objects, serialize to compact JSON
            return JsonSerializer.Serialize(obj, _jsonOptions);
        }
        catch
        {
            return obj.ToString() ?? "{}";
        }
    }

    private void WriteLog(string logLine)
    {
        // Write to console
        if (_logToConsole)
        {
            Console.WriteLine(logLine);
        }

        // Write to file asynchronously
        if (_logToFile)
        {
            _ = Task.Run(async () =>
            {
                await _fileLock.WaitAsync();
                try
                {
                    var logFile = GetLogFilePath();
                    await File.AppendAllTextAsync(logFile, logLine + Environment.NewLine);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error writing minimal log to file");
                }
                finally
                {
                    _fileLock.Release();
                }
            });
        }
    }

    private string GetLogFilePath()
    {
        var date = DateTime.UtcNow.ToString("yyyy-MM-dd");
        var fileName = $"minimal_{date}.log";
        return Path.Combine(_logsDirectory, fileName);
    }
}
