using System.Data;
using System.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Rock_Rivals_BackEnd.Models.Entities;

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

    public DatabaseService(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection") 
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
    }

    public async Task<DataTable> ExecuteQueryAsync(string query, Dictionary<string, object>? parameters = null)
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
        
        return dataTable;
    }

    public async Task<int> ExecuteNonQueryAsync(string command, Dictionary<string, object>? parameters = null)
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
        return await sqlCommand.ExecuteNonQueryAsync();
    }

    public async Task<object?> ExecuteScalarAsync(string command, Dictionary<string, object>? parameters = null)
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
        return result == DBNull.Value ? null : result;
    }

    public async Task<DataTable> ExecuteStoredProcedureAsync(string procedureName, Dictionary<string, object>? parameters = null)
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
        
        return dataTable;
    }
}
