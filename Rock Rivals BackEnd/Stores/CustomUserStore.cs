using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Rock_Rivals_BackEnd.Models.Identity;
using System.Data.SqlClient;
using System.Security.Claims;

namespace Rock_Rivals_BackEnd.Stores;

public class CustomUserStore : IUserStore<ApplicationUser>, IUserPasswordStore<ApplicationUser>, IUserEmailStore<ApplicationUser>, IUserRoleStore<ApplicationUser>
{
    private readonly string _connectionString;
    private readonly ILogger<CustomUserStore> _logger;

    public CustomUserStore(IConfiguration configuration, ILogger<CustomUserStore> logger)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")!;
        _logger = logger;
    }

    #region IUserStore Implementation

    public async Task<IdentityResult> CreateAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var command = new SqlCommand(@"
                INSERT INTO AspNetUsers (Id, UserName, Email, EmailConfirmed, PasswordHash, SecurityStamp, 
                                       PhoneNumber, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, 
                                       AccessFailedCount, IsActive, entry_date, last_login_at, full_name_en, 
                                       full_name_ar, first_name_en, first_name_ar, last_name_en, last_name_ar)
                VALUES (@Id, @UserName, @Email, @EmailConfirmed, @PasswordHash, @SecurityStamp, 
                        @PhoneNumber, @PhoneNumberConfirmed, @TwoFactorEnabled, @LockoutEnabled, 
                        @AccessFailedCount, @IsActive, @EntryDate, @LastLoginAt, @FullNameEn, 
                        @FullNameAr, @FirstNameEn, @FirstNameAr, @LastNameEn, @LastNameAr)",
                connection);

            command.Parameters.AddWithValue("@Id", user.Id);
            command.Parameters.AddWithValue("@UserName", user.UserName ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@Email", user.Email ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@EmailConfirmed", user.EmailConfirmed);
            command.Parameters.AddWithValue("@PasswordHash", user.PasswordHash ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@SecurityStamp", user.SecurityStamp ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@PhoneNumber", user.PhoneNumber ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@PhoneNumberConfirmed", user.PhoneNumberConfirmed);
            command.Parameters.AddWithValue("@TwoFactorEnabled", user.TwoFactorEnabled);
            command.Parameters.AddWithValue("@LockoutEnabled", user.LockoutEnabled);
            command.Parameters.AddWithValue("@AccessFailedCount", user.AccessFailedCount);
            command.Parameters.AddWithValue("@IsActive", user.IsActive ? 1 : 0);
            command.Parameters.AddWithValue("@EntryDate", user.CreatedAt);
            command.Parameters.AddWithValue("@LastLoginAt", user.LastLoginAt ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@FullNameEn", user.FullNameEn ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@FullNameAr", user.FullNameAr ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@FirstNameEn", user.FirstNameEn ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@FirstNameAr", user.FirstNameAr ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@LastNameEn", user.LastNameEn ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@LastNameAr", user.LastNameAr ?? (object)DBNull.Value);

            await command.ExecuteNonQueryAsync(cancellationToken);
            return IdentityResult.Success;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating user: {UserId}", user.Id);
            return IdentityResult.Failed(new IdentityError { Description = ex.Message });
        }
    }

    public async Task<IdentityResult> DeleteAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var command = new SqlCommand("DELETE FROM AspNetUsers WHERE Id = @Id", connection);
            command.Parameters.AddWithValue("@Id", user.Id);

            await command.ExecuteNonQueryAsync(cancellationToken);
            return IdentityResult.Success;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting user: {UserId}", user.Id);
            return IdentityResult.Failed(new IdentityError { Description = ex.Message });
        }
    }

    public async Task<ApplicationUser?> FindByIdAsync(string userId, CancellationToken cancellationToken)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var command = new SqlCommand(@"
                SELECT Id, UserName, Email, EmailConfirmed, PasswordHash, SecurityStamp, 
                       PhoneNumber, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, 
                       AccessFailedCount, IsActive, entry_date, last_login_at, full_name_en, 
                       full_name_ar, first_name_en, first_name_ar, last_name_en, last_name_ar
                FROM AspNetUsers 
                WHERE Id = @Id", connection);
            command.Parameters.AddWithValue("@Id", userId);

            using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                return MapUserFromReader(reader);
            }
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding user by ID: {UserId}", userId);
            return null;
        }
    }

    public async Task<ApplicationUser?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var command = new SqlCommand(@"
                SELECT Id, UserName, Email, EmailConfirmed, PasswordHash, SecurityStamp, 
                       PhoneNumber, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, 
                       AccessFailedCount, IsActive, entry_date, last_login_at, full_name_en, 
                       full_name_ar, first_name_en, first_name_ar, last_name_en, last_name_ar
                FROM AspNetUsers 
                WHERE UserName = @UserName", connection);
            command.Parameters.AddWithValue("@UserName", normalizedUserName);

            using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                return MapUserFromReader(reader);
            }
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding user by name: {UserName}", normalizedUserName);
            return null;
        }
    }

    public Task<string?> GetNormalizedUserNameAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        return Task.FromResult(user.UserName?.ToUpperInvariant());
    }

    public Task<string> GetUserIdAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        return Task.FromResult(user.Id);
    }

    public Task<string?> GetUserNameAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        return Task.FromResult(user.UserName);
    }

    public Task SetNormalizedUserNameAsync(ApplicationUser user, string? normalizedName, CancellationToken cancellationToken)
    {
        // We don't store normalized names separately in our schema
        return Task.CompletedTask;
    }

    public Task SetUserNameAsync(ApplicationUser user, string? userName, CancellationToken cancellationToken)
    {
        user.UserName = userName;
        return Task.CompletedTask;
    }

    public async Task<IdentityResult> UpdateAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var command = new SqlCommand(@"
                UPDATE AspNetUsers 
                SET UserName = @UserName, Email = @Email, EmailConfirmed = @EmailConfirmed, 
                    PasswordHash = @PasswordHash, SecurityStamp = @SecurityStamp, 
                    PhoneNumber = @PhoneNumber, PhoneNumberConfirmed = @PhoneNumberConfirmed, 
                    TwoFactorEnabled = @TwoFactorEnabled, LockoutEnabled = @LockoutEnabled, 
                    AccessFailedCount = @AccessFailedCount, IsActive = @IsActive, 
                    last_login_at = @LastLoginAt
                WHERE Id = @Id", connection);

            command.Parameters.AddWithValue("@Id", user.Id);
            command.Parameters.AddWithValue("@UserName", user.UserName ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@Email", user.Email ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@EmailConfirmed", user.EmailConfirmed);
            command.Parameters.AddWithValue("@PasswordHash", user.PasswordHash ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@SecurityStamp", user.SecurityStamp ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@PhoneNumber", user.PhoneNumber ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@PhoneNumberConfirmed", user.PhoneNumberConfirmed);
            command.Parameters.AddWithValue("@TwoFactorEnabled", user.TwoFactorEnabled);
            command.Parameters.AddWithValue("@LockoutEnabled", user.LockoutEnabled);
            command.Parameters.AddWithValue("@AccessFailedCount", user.AccessFailedCount);
            command.Parameters.AddWithValue("@IsActive", user.IsActive ? 1 : 0);
            command.Parameters.AddWithValue("@LastLoginAt", user.LastLoginAt ?? (object)DBNull.Value);

            await command.ExecuteNonQueryAsync(cancellationToken);
            return IdentityResult.Success;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating user: {UserId}", user.Id);
            return IdentityResult.Failed(new IdentityError { Description = ex.Message });
        }
    }

    #endregion

    #region IUserPasswordStore Implementation

    public Task<string?> GetPasswordHashAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        return Task.FromResult(user.PasswordHash);
    }

    public Task<bool> HasPasswordAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        return Task.FromResult(!string.IsNullOrEmpty(user.PasswordHash));
    }

    public Task SetPasswordHashAsync(ApplicationUser user, string? passwordHash, CancellationToken cancellationToken)
    {
        user.PasswordHash = passwordHash;
        return Task.CompletedTask;
    }

    #endregion

    #region IUserEmailStore Implementation

    public async Task<ApplicationUser?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var command = new SqlCommand(@"
                SELECT Id, UserName, Email, EmailConfirmed, PasswordHash, SecurityStamp, 
                       PhoneNumber, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, 
                       AccessFailedCount, IsActive, entry_date, last_login_at, full_name_en, 
                       full_name_ar, first_name_en, first_name_ar, last_name_en, last_name_ar
                FROM AspNetUsers 
                WHERE Email = @Email", connection);
            command.Parameters.AddWithValue("@Email", normalizedEmail);

            using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                return MapUserFromReader(reader);
            }
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding user by email: {Email}", normalizedEmail);
            return null;
        }
    }

    public Task<string?> GetEmailAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        return Task.FromResult(user.Email);
    }

    public Task<bool> GetEmailConfirmedAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        return Task.FromResult(user.EmailConfirmed);
    }

    public Task<string?> GetNormalizedEmailAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        return Task.FromResult(user.Email?.ToUpperInvariant());
    }

    public Task SetEmailAsync(ApplicationUser user, string? email, CancellationToken cancellationToken)
    {
        user.Email = email;
        return Task.CompletedTask;
    }

    public Task SetEmailConfirmedAsync(ApplicationUser user, bool confirmed, CancellationToken cancellationToken)
    {
        user.EmailConfirmed = confirmed;
        return Task.CompletedTask;
    }

    public Task SetNormalizedEmailAsync(ApplicationUser user, string? normalizedEmail, CancellationToken cancellationToken)
    {
        // We don't store normalized emails separately in our schema
        return Task.CompletedTask;
    }

    #endregion

    #region IUserRoleStore Implementation

    public async Task AddToRoleAsync(ApplicationUser user, string roleName, CancellationToken cancellationToken)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            // First, get the role ID
            var roleCommand = new SqlCommand("SELECT Id FROM AspNetRoles WHERE Name = @RoleName", connection);
            roleCommand.Parameters.AddWithValue("@RoleName", roleName);
            var roleId = await roleCommand.ExecuteScalarAsync(cancellationToken);

            if (roleId != null)
            {
                var command = new SqlCommand(@"
                    INSERT INTO AspNetUserRoles (UserId, RoleId) 
                    VALUES (@UserId, @RoleId)", connection);
                command.Parameters.AddWithValue("@UserId", user.Id);
                command.Parameters.AddWithValue("@RoleId", roleId);

                await command.ExecuteNonQueryAsync(cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding user to role: {UserId}, {RoleName}", user.Id, roleName);
        }
    }

    public async Task RemoveFromRoleAsync(ApplicationUser user, string roleName, CancellationToken cancellationToken)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var command = new SqlCommand(@"
                DELETE FROM AspNetUserRoles 
                WHERE UserId = @UserId AND RoleId = (SELECT Id FROM AspNetRoles WHERE Name = @RoleName)", connection);
            command.Parameters.AddWithValue("@UserId", user.Id);
            command.Parameters.AddWithValue("@RoleName", roleName);

            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing user from role: {UserId}, {RoleName}", user.Id, roleName);
        }
    }

    public async Task<IList<string>> GetRolesAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var command = new SqlCommand(@"
                SELECT r.Name 
                FROM AspNetRoles r
                INNER JOIN AspNetUserRoles ur ON r.Id = ur.RoleId
                WHERE ur.UserId = @UserId", connection);
            command.Parameters.AddWithValue("@UserId", user.Id);

            var roles = new List<string>();
            using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                roles.Add(reader.GetString(reader.GetOrdinal("Name")));
            }
            return roles;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user roles: {UserId}", user.Id);
            return new List<string>();
        }
    }

    public async Task<bool> IsInRoleAsync(ApplicationUser user, string roleName, CancellationToken cancellationToken)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var command = new SqlCommand(@"
                SELECT COUNT(1) 
                FROM AspNetUserRoles ur
                INNER JOIN AspNetRoles r ON ur.RoleId = r.Id
                WHERE ur.UserId = @UserId AND r.Name = @RoleName", connection);
            command.Parameters.AddWithValue("@UserId", user.Id);
            command.Parameters.AddWithValue("@RoleName", roleName);

            var count = await command.ExecuteScalarAsync(cancellationToken);
            return Convert.ToInt32(count) > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking user role: {UserId}, {RoleName}", user.Id, roleName);
            return false;
        }
    }

    public async Task<IList<ApplicationUser>> GetUsersInRoleAsync(string roleName, CancellationToken cancellationToken)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var command = new SqlCommand(@"
                SELECT u.Id, u.UserName, u.Email, u.EmailConfirmed, u.PasswordHash, u.SecurityStamp, 
                       u.PhoneNumber, u.PhoneNumberConfirmed, u.TwoFactorEnabled, u.LockoutEnabled, 
                       u.AccessFailedCount, u.IsActive, u.entry_date, u.last_login_at, u.full_name_en, 
                       u.full_name_ar, u.first_name_en, u.first_name_ar, u.last_name_en, u.last_name_ar
                FROM AspNetUsers u
                INNER JOIN AspNetUserRoles ur ON u.Id = ur.UserId
                INNER JOIN AspNetRoles r ON ur.RoleId = r.Id
                WHERE r.Name = @RoleName", connection);
            command.Parameters.AddWithValue("@RoleName", roleName);

            var users = new List<ApplicationUser>();
            using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                users.Add(MapUserFromReader(reader));
            }
            return users;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting users in role: {RoleName}", roleName);
            return new List<ApplicationUser>();
        }
    }

    #endregion

    #region Helper Methods

    private ApplicationUser MapUserFromReader(SqlDataReader reader)
    {
        return new ApplicationUser
        {
            Id = reader.GetString(reader.GetOrdinal("Id")),
            UserName = reader.IsDBNull(reader.GetOrdinal("UserName")) ? null : reader.GetString(reader.GetOrdinal("UserName")),
            Email = reader.IsDBNull(reader.GetOrdinal("Email")) ? null : reader.GetString(reader.GetOrdinal("Email")),
            EmailConfirmed = reader.GetBoolean(reader.GetOrdinal("EmailConfirmed")),
            PasswordHash = reader.IsDBNull(reader.GetOrdinal("PasswordHash")) ? null : reader.GetString(reader.GetOrdinal("PasswordHash")),
            SecurityStamp = reader.IsDBNull(reader.GetOrdinal("SecurityStamp")) ? null : reader.GetString(reader.GetOrdinal("SecurityStamp")),
            PhoneNumber = reader.IsDBNull(reader.GetOrdinal("PhoneNumber")) ? null : reader.GetString(reader.GetOrdinal("PhoneNumber")),
            PhoneNumberConfirmed = reader.GetBoolean(reader.GetOrdinal("PhoneNumberConfirmed")),
            TwoFactorEnabled = reader.GetBoolean(reader.GetOrdinal("TwoFactorEnabled")),
            LockoutEnabled = reader.GetBoolean(reader.GetOrdinal("LockoutEnabled")),
            AccessFailedCount = reader.GetInt32(reader.GetOrdinal("AccessFailedCount")),
            IsActive = reader.GetInt32(reader.GetOrdinal("IsActive")) == 1,
            CreatedAt = reader.GetDateTime(reader.GetOrdinal("entry_date")),
            LastLoginAt = reader.IsDBNull(reader.GetOrdinal("last_login_at")) ? null : reader.GetDateTime(reader.GetOrdinal("last_login_at")),
            FullNameEn = reader.IsDBNull(reader.GetOrdinal("full_name_en")) ? null : reader.GetString(reader.GetOrdinal("full_name_en")),
            FullNameAr = reader.IsDBNull(reader.GetOrdinal("full_name_ar")) ? null : reader.GetString(reader.GetOrdinal("full_name_ar")),
            FirstNameEn = reader.IsDBNull(reader.GetOrdinal("first_name_en")) ? null : reader.GetString(reader.GetOrdinal("first_name_en")),
            FirstNameAr = reader.IsDBNull(reader.GetOrdinal("first_name_ar")) ? null : reader.GetString(reader.GetOrdinal("first_name_ar")),
            LastNameEn = reader.IsDBNull(reader.GetOrdinal("last_name_en")) ? null : reader.GetString(reader.GetOrdinal("last_name_en")),
            LastNameAr = reader.IsDBNull(reader.GetOrdinal("last_name_ar")) ? null : reader.GetString(reader.GetOrdinal("last_name_ar"))
        };
    }

    #endregion

    #region IDisposable

    public void Dispose()
    {
        // Nothing to dispose
    }

    #endregion
}
