using System.Data;
using System.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Rock_Rivals_BackEnd.Models.Entities;
using Rock_Rivals_BackEnd.Services.Interfaces;
using System.Diagnostics;

namespace Rock_Rivals_BackEnd.Services;

public interface IDatabaseService
{
    Task<DataTable> ExecuteQueryAsync(string query, Dictionary<string, object>? parameters = null);
    Task<int> ExecuteNonQueryAsync(string command, Dictionary<string, object>? parameters = null);
    Task<object?> ExecuteScalarAsync(string command, Dictionary<string, object>? parameters = null);
    Task<DataTable> ExecuteStoredProcedureAsync(string procedureName, Dictionary<string, object>? parameters = null);
}

public class DatabaseService : IDatabaseService
{
    private readonly string _connectionString;
    private readonly IApplicationLogger? _appLogger;

    public DatabaseService(IConfiguration configuration, IApplicationLogger? appLogger = null)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection") 
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
        _appLogger = appLogger;
    }

    public async Task<DataTable> ExecuteQueryAsync(string query, Dictionary<string, object>? parameters = null)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("DatabaseService", nameof(DatabaseService), nameof(ExecuteQueryAsync), new Dictionary<string, object?> { ["query"] = query.Substring(0, Math.Min(100, query.Length)), ["parameterCount"] = parameters?.Count ?? 0 }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            using var connection = new SqlConnection(_connectionString);
            using var command = new SqlCommand(query, connection);
            
            if (parameters != null)
            {
                foreach (var param in parameters)
                {
                    command.Parameters.AddWithValue(param.Key, param.Value ?? DBNull.Value);
                }
            }

            var dataTable = new DataTable();
            await connection.OpenAsync();
            
            using var reader = await command.ExecuteReaderAsync();
            dataTable.Load(reader);
            
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("DatabaseService", nameof(DatabaseService), nameof(ExecuteQueryAsync), new { rowCount = dataTable.Rows.Count }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }
            
            return dataTable;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("DatabaseService", $"Exception in {nameof(ExecuteQueryAsync)}", ex, new Dictionary<string, object?> { ["query"] = query.Substring(0, Math.Min(100, query.Length)) }, correlationId);
            }
            throw;
        }
    }

    public async Task<int> ExecuteNonQueryAsync(string command, Dictionary<string, object>? parameters = null)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("DatabaseService", nameof(DatabaseService), nameof(ExecuteNonQueryAsync), new Dictionary<string, object?> { ["command"] = command.Substring(0, Math.Min(100, command.Length)), ["parameterCount"] = parameters?.Count ?? 0 }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            using var connection = new SqlConnection(_connectionString);
            using var sqlCommand = new SqlCommand(command, connection);
            
            if (parameters != null)
            {
                foreach (var param in parameters)
                {
                    sqlCommand.Parameters.AddWithValue(param.Key, param.Value ?? DBNull.Value);
                }
            }

            await connection.OpenAsync();
            var result = await sqlCommand.ExecuteNonQueryAsync();
            
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("DatabaseService", nameof(DatabaseService), nameof(ExecuteNonQueryAsync), new { rowsAffected = result }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }
            
            return result;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("DatabaseService", $"Exception in {nameof(ExecuteNonQueryAsync)}", ex, new Dictionary<string, object?> { ["command"] = command.Substring(0, Math.Min(100, command.Length)) }, correlationId);
            }
            throw;
        }
    }

    public async Task<object?> ExecuteScalarAsync(string command, Dictionary<string, object>? parameters = null)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("DatabaseService", nameof(DatabaseService), nameof(ExecuteScalarAsync), new Dictionary<string, object?> { ["command"] = command.Substring(0, Math.Min(100, command.Length)), ["parameterCount"] = parameters?.Count ?? 0 }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            using var connection = new SqlConnection(_connectionString);
            using var sqlCommand = new SqlCommand(command, connection);
            
            if (parameters != null)
            {
                foreach (var param in parameters)
                {
                    sqlCommand.Parameters.AddWithValue(param.Key, param.Value ?? DBNull.Value);
                }
            }

            await connection.OpenAsync();
            var result = await sqlCommand.ExecuteScalarAsync();
            var finalResult = result == DBNull.Value ? null : result;
            
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("DatabaseService", nameof(DatabaseService), nameof(ExecuteScalarAsync), new { result = finalResult != null ? "HasValue" : "Null" }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }
            
            return finalResult;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("DatabaseService", $"Exception in {nameof(ExecuteScalarAsync)}", ex, new Dictionary<string, object?> { ["command"] = command.Substring(0, Math.Min(100, command.Length)) }, correlationId);
            }
            throw;
        }
    }

    public async Task<DataTable> ExecuteStoredProcedureAsync(string procedureName, Dictionary<string, object>? parameters = null)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("DatabaseService", nameof(DatabaseService), nameof(ExecuteStoredProcedureAsync), new Dictionary<string, object?> { ["procedureName"] = procedureName, ["parameterCount"] = parameters?.Count ?? 0 }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            using var connection = new SqlConnection(_connectionString);
            using var command = new SqlCommand(procedureName, connection)
            {
                CommandType = CommandType.StoredProcedure
            };
            
            if (parameters != null)
            {
                foreach (var param in parameters)
                {
                    command.Parameters.AddWithValue(param.Key, param.Value ?? DBNull.Value);
                }
            }

            var dataTable = new DataTable();
            await connection.OpenAsync();
            
            using var reader = await command.ExecuteReaderAsync();
            dataTable.Load(reader);
            
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("DatabaseService", nameof(DatabaseService), nameof(ExecuteStoredProcedureAsync), new { rowCount = dataTable.Rows.Count }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }
            
            return dataTable;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("DatabaseService", $"Exception in {nameof(ExecuteStoredProcedureAsync)}", ex, new Dictionary<string, object?> { ["procedureName"] = procedureName }, correlationId);
            }
            throw;
        }
    }
}
