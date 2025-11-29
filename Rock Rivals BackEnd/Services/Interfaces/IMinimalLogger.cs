namespace Rock_Rivals_BackEnd.Services.Interfaces;

/// <summary>
/// Minimal logger interface for concise, single-line logging
/// </summary>
public interface IMinimalLogger
{
    /// <summary>
    /// Log successful method execution with input/output
    /// </summary>
    void LogInfo(string className, string methodName, string? userId, object? input, object? output, string action, double executionTimeMs);

    /// <summary>
    /// Log error with input parameters and error message
    /// </summary>
    void LogError(string className, string methodName, string? userId, object? input, string error);

    /// <summary>
    /// Log simple message without input/output
    /// </summary>
    void LogSimple(string className, string methodName, string? userId, string action, double? executionTimeMs = null);
}
