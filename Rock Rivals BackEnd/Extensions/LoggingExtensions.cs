using Rock_Rivals_BackEnd.Services;
using Rock_Rivals_BackEnd.Services.Interfaces;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Rock_Rivals_BackEnd.Extensions;

/// <summary>
/// Extension methods for easy logging
/// </summary>
public static class LoggingExtensions
{
    /// <summary>
    /// Log method entry and exit with automatic timing
    /// </summary>
    public static async Task<T> LogMethodAsync<T>(
        this IApplicationLogger logger,
        string category,
        string className,
        [CallerMemberName] string methodName = "",
        Func<Task<T>>? method = null,
        Dictionary<string, object?>? parameters = null,
        string? correlationId = null)
    {
        var corrId = correlationId ?? logger.GetCurrentCorrelationId() ?? logger.GenerateCorrelationId();
        logger.SetCorrelationId(corrId);

        logger.LogMethodEntry(category, className, methodName, parameters, corrId);

        var stopwatch = Stopwatch.StartNew();
        try
        {
            if (method == null)
            {
                throw new ArgumentNullException(nameof(method));
            }

            var result = await method();
            stopwatch.Stop();

            logger.LogMethodExit(category, className, methodName, result, stopwatch.Elapsed.TotalMilliseconds, corrId);
            return result;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            logger.LogError(category, $"Exception in {className}.{methodName}", ex, parameters, corrId);
            throw;
        }
    }

    /// <summary>
    /// Log synchronous method entry and exit with automatic timing
    /// </summary>
    public static T LogMethod<T>(
        this IApplicationLogger logger,
        string category,
        string className,
        [CallerMemberName] string methodName = "",
        Func<T>? method = null,
        Dictionary<string, object?>? parameters = null,
        string? correlationId = null)
    {
        var corrId = correlationId ?? logger.GetCurrentCorrelationId() ?? logger.GenerateCorrelationId();
        logger.SetCorrelationId(corrId);

        logger.LogMethodEntry(category, className, methodName, parameters, corrId);

        var stopwatch = Stopwatch.StartNew();
        try
        {
            if (method == null)
            {
                throw new ArgumentNullException(nameof(method));
            }

            var result = method();
            stopwatch.Stop();

            logger.LogMethodExit(category, className, methodName, result, stopwatch.Elapsed.TotalMilliseconds, corrId);
            return result;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            logger.LogError(category, $"Exception in {className}.{methodName}", ex, parameters, corrId);
            throw;
        }
    }

    /// <summary>
    /// Log async void method (fire and forget)
    /// </summary>
    public static async Task LogMethodAsync(
        this IApplicationLogger logger,
        string category,
        string className,
        [CallerMemberName] string methodName = "",
        Func<Task>? method = null,
        Dictionary<string, object?>? parameters = null,
        string? correlationId = null)
    {
        var corrId = correlationId ?? logger.GetCurrentCorrelationId() ?? logger.GenerateCorrelationId();
        logger.SetCorrelationId(corrId);

        logger.LogMethodEntry(category, className, methodName, parameters, corrId);

        var stopwatch = Stopwatch.StartNew();
        try
        {
            if (method == null)
            {
                throw new ArgumentNullException(nameof(method));
            }

            await method();
            stopwatch.Stop();

            logger.LogMethodExit(category, className, methodName, null, stopwatch.Elapsed.TotalMilliseconds, corrId);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            logger.LogError(category, $"Exception in {className}.{methodName}", ex, parameters, corrId);
            throw;
        }
    }

    /// <summary>
    /// Set correlation ID in async context
    /// </summary>
    public static void SetCorrelationId(this IApplicationLogger logger, string correlationId)
    {
        if (logger is ApplicationLogger appLogger)
        {
            appLogger.SetCorrelationId(correlationId);
        }
    }

    /// <summary>
    /// Create parameters dictionary from anonymous object
    /// </summary>
    public static Dictionary<string, object?> ToParameters(this object? obj)
    {
        if (obj == null) return new Dictionary<string, object?>();

        var dict = new Dictionary<string, object?>();
        var properties = obj.GetType().GetProperties();
        foreach (var prop in properties)
        {
            try
            {
                var value = prop.GetValue(obj);
                // Avoid logging large objects or circular references
                if (value != null && !value.GetType().IsClass || value is string || value is ValueType)
                {
                    dict[prop.Name] = value;
                }
                else
                {
                    dict[prop.Name] = $"[{value?.GetType().Name ?? "null"}]";
                }
            }
            catch
            {
                dict[prop.Name] = "[Error reading property]";
            }
        }
        return dict;
    }
}

