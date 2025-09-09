using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using System.Data.SqlClient;

namespace Rock_Rivals_BackEnd.Stores;

public class CustomRoleStore : IRoleStore<IdentityRole>
{
    private readonly string _connectionString;
    private readonly ILogger<CustomRoleStore> _logger;

    public CustomRoleStore(IConfiguration configuration, ILogger<CustomRoleStore> logger)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")!;
        _logger = logger;
    }

    public async Task<IdentityResult> CreateAsync(IdentityRole role, CancellationToken cancellationToken)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var command = new SqlCommand(@"
                INSERT INTO AspNetRoles (Id, Name, NormalizedName, ConcurrencyStamp)
                VALUES (@Id, @Name, @NormalizedName, @ConcurrencyStamp)", connection);

            command.Parameters.AddWithValue("@Id", role.Id);
            command.Parameters.AddWithValue("@Name", role.Name ?? string.Empty);
            command.Parameters.AddWithValue("@NormalizedName", role.NormalizedName ?? string.Empty);
            command.Parameters.AddWithValue("@ConcurrencyStamp", role.ConcurrencyStamp ?? Guid.NewGuid().ToString());

            await command.ExecuteNonQueryAsync(cancellationToken);
            return IdentityResult.Success;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating role: {RoleId}", role.Id);
            return IdentityResult.Failed(new IdentityError { Description = ex.Message });
        }
    }

    public async Task<IdentityResult> DeleteAsync(IdentityRole role, CancellationToken cancellationToken)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var command = new SqlCommand("DELETE FROM AspNetRoles WHERE Id = @Id", connection);
            command.Parameters.AddWithValue("@Id", role.Id);

            await command.ExecuteNonQueryAsync(cancellationToken);
            return IdentityResult.Success;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting role: {RoleId}", role.Id);
            return IdentityResult.Failed(new IdentityError { Description = ex.Message });
        }
    }

    public async Task<IdentityRole?> FindByIdAsync(string roleId, CancellationToken cancellationToken)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var command = new SqlCommand(@"
                SELECT Id, Name, NormalizedName, ConcurrencyStamp
                FROM AspNetRoles 
                WHERE Id = @Id", connection);
            command.Parameters.AddWithValue("@Id", roleId);

            using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                return MapRoleFromReader(reader);
            }
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding role by ID: {RoleId}", roleId);
            return null;
        }
    }

    public async Task<IdentityRole?> FindByNameAsync(string normalizedRoleName, CancellationToken cancellationToken)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var command = new SqlCommand(@"
                SELECT Id, Name, NormalizedName, ConcurrencyStamp
                FROM AspNetRoles 
                WHERE Name = @Name", connection);
            command.Parameters.AddWithValue("@Name", normalizedRoleName);

            using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                return MapRoleFromReader(reader);
            }
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding role by name: {RoleName}", normalizedRoleName);
            return null;
        }
    }

    public Task<string?> GetNormalizedRoleNameAsync(IdentityRole role, CancellationToken cancellationToken)
    {
        return Task.FromResult(role.NormalizedName);
    }

    public Task<string> GetRoleIdAsync(IdentityRole role, CancellationToken cancellationToken)
    {
        return Task.FromResult(role.Id);
    }

    public Task<string?> GetRoleNameAsync(IdentityRole role, CancellationToken cancellationToken)
    {
        return Task.FromResult(role.Name);
    }

    public Task SetNormalizedRoleNameAsync(IdentityRole role, string? normalizedName, CancellationToken cancellationToken)
    {
        role.NormalizedName = normalizedName;
        return Task.CompletedTask;
    }

    public Task SetRoleNameAsync(IdentityRole role, string? roleName, CancellationToken cancellationToken)
    {
        role.Name = roleName;
        return Task.CompletedTask;
    }

    public async Task<IdentityResult> UpdateAsync(IdentityRole role, CancellationToken cancellationToken)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var command = new SqlCommand(@"
                UPDATE AspNetRoles 
                SET Name = @Name, NormalizedName = @NormalizedName, ConcurrencyStamp = @ConcurrencyStamp
                WHERE Id = @Id", connection);

            command.Parameters.AddWithValue("@Id", role.Id);
            command.Parameters.AddWithValue("@Name", role.Name ?? string.Empty);
            command.Parameters.AddWithValue("@NormalizedName", role.NormalizedName ?? string.Empty);
            command.Parameters.AddWithValue("@ConcurrencyStamp", role.ConcurrencyStamp ?? Guid.NewGuid().ToString());

            await command.ExecuteNonQueryAsync(cancellationToken);
            return IdentityResult.Success;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating role: {RoleId}", role.Id);
            return IdentityResult.Failed(new IdentityError { Description = ex.Message });
        }
    }

    private IdentityRole MapRoleFromReader(SqlDataReader reader)
    {
        return new IdentityRole
        {
            Id = reader.GetString(reader.GetOrdinal("Id")),
            Name = reader.IsDBNull(reader.GetOrdinal("Name")) ? null : reader.GetString(reader.GetOrdinal("Name")),
            NormalizedName = reader.IsDBNull(reader.GetOrdinal("NormalizedName")) ? null : reader.GetString(reader.GetOrdinal("NormalizedName")),
            ConcurrencyStamp = reader.IsDBNull(reader.GetOrdinal("ConcurrencyStamp")) ? null : reader.GetString(reader.GetOrdinal("ConcurrencyStamp"))
        };
    }

    public void Dispose()
    {
        // Nothing to dispose
    }
}
