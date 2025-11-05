using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Rock_Rivals_BackEnd.Models.Identity;
using System.Data.SqlClient;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;

namespace Rock_Rivals_BackEnd.Stores;

public class CustomUserStore : IUserStore<ApplicationUser>, IUserPasswordStore<ApplicationUser>, IUserEmailStore<ApplicationUser>, IUserRoleStore<ApplicationUser>, IUserLoginStore<ApplicationUser>, IQueryableUserStore<ApplicationUser>
{
    private readonly string _connectionString;
    private readonly ILogger<CustomUserStore> _logger;

    public CustomUserStore(IConfiguration configuration, ILogger<CustomUserStore> logger)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")!;
        _logger = logger;
    }

    #region IQueryableUserStore Implementation

    public IQueryable<ApplicationUser> Users
    {
        get
        {
            // Create a custom IQueryable that wraps our database operations
            return new CustomUserQueryable(_connectionString, _logger);
        }
    }

    #endregion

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
                                       full_name_ar, first_name_en, first_name_ar, last_name_en, last_name_ar, 
                                       role_name, google_user_id, is_google_user, apple_id, is_apple_user, 
                                       country_id, shipping_country_id, is_approved, is_data_completed, is_deleted)
                VALUES (@Id, @UserName, @Email, @EmailConfirmed, @PasswordHash, @SecurityStamp, 
                        @PhoneNumber, @PhoneNumberConfirmed, @TwoFactorEnabled, @LockoutEnabled, 
                        @AccessFailedCount, @IsActive, @EntryDate, @LastLoginAt, @FullNameEn, 
                        @FullNameAr, @FirstNameEn, @FirstNameAr, @LastNameEn, @LastNameAr, @RoleName,
                        @GoogleUserId, @IsGoogleUser, @AppleId, @IsAppleUser, @CountryId, @ShippingCountryId,
                        @IsApproved, @IsDataCompleted, @IsDeleted)",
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
            command.Parameters.AddWithValue("@RoleName", user.RoleName ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@GoogleUserId", user.GoogleUserId ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@IsGoogleUser", user.IsGoogleUser.HasValue ? (user.IsGoogleUser.Value ? 1 : 0) : (object)DBNull.Value);
            command.Parameters.AddWithValue("@AppleId", user.AppleId ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@IsAppleUser", user.IsAppleUser.HasValue ? (user.IsAppleUser.Value ? 1 : 0) : (object)DBNull.Value);
            command.Parameters.AddWithValue("@CountryId", user.CountryId ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@ShippingCountryId", user.ShippingCountryId ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@IsApproved", user.IsApproved ? 1 : 0);
            command.Parameters.AddWithValue("@IsDataCompleted", user.IsDataCompleted ? 1 : 0);
            command.Parameters.AddWithValue("@IsDeleted", user.IsDeleted ? 1 : 0);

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
                       full_name_ar, first_name_en, first_name_ar, last_name_en, last_name_ar,
                       Phone, Mobile, date_of_birth, role_name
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
                       full_name_ar, first_name_en, first_name_ar, last_name_en, last_name_ar,
                       Phone, Mobile, date_of_birth, role_name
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
                       full_name_ar, first_name_en, first_name_ar, last_name_en, last_name_ar,
                       Phone, Mobile, date_of_birth, role_name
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
                var roleName = GetStringValue(reader, "Name");
                if (!string.IsNullOrEmpty(roleName))
                {
                    roles.Add(roleName);
                }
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
                       u.full_name_ar, u.first_name_en, u.first_name_ar, u.last_name_en, u.last_name_ar,
                       u.Phone, u.Mobile, u.date_of_birth, u.role_name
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

    #region IUserLoginStore Implementation

    public async Task AddLoginAsync(ApplicationUser user, UserLoginInfo login, CancellationToken cancellationToken)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var command = new SqlCommand(@"
                INSERT INTO AspNetUserLogins (LoginProvider, ProviderKey, UserId)
                VALUES (@LoginProvider, @ProviderKey, @UserId)", connection);

            command.Parameters.AddWithValue("@LoginProvider", login.LoginProvider);
            command.Parameters.AddWithValue("@ProviderKey", login.ProviderKey);
            command.Parameters.AddWithValue("@UserId", user.Id);

            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding login for user: {UserId}, Provider: {LoginProvider}", user.Id, login.LoginProvider);
            throw;
        }
    }

    public async Task RemoveLoginAsync(ApplicationUser user, string loginProvider, string providerKey, CancellationToken cancellationToken)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var command = new SqlCommand(@"
                DELETE FROM AspNetUserLogins 
                WHERE UserId = @UserId AND LoginProvider = @LoginProvider AND ProviderKey = @ProviderKey", connection);

            command.Parameters.AddWithValue("@UserId", user.Id);
            command.Parameters.AddWithValue("@LoginProvider", loginProvider);
            command.Parameters.AddWithValue("@ProviderKey", providerKey);

            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing login for user: {UserId}, Provider: {LoginProvider}", user.Id, loginProvider);
            throw;
        }
    }

    public async Task<IList<UserLoginInfo>> GetLoginsAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var command = new SqlCommand(@"
                SELECT LoginProvider, ProviderKey
                FROM AspNetUserLogins
                WHERE UserId = @UserId", connection);

            command.Parameters.AddWithValue("@UserId", user.Id);

            var logins = new List<UserLoginInfo>();
            using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var loginProvider = GetStringValue(reader, "LoginProvider") ?? string.Empty;
                var providerKey = GetStringValue(reader, "ProviderKey") ?? string.Empty;

                // ProviderDisplayName is not stored in the database, so we use the loginProvider as the display name
                logins.Add(new UserLoginInfo(loginProvider, providerKey, loginProvider));
            }

            return logins;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting logins for user: {UserId}", user.Id);
            return new List<UserLoginInfo>();
        }
    }

    public async Task<ApplicationUser?> FindByLoginAsync(string loginProvider, string providerKey, CancellationToken cancellationToken)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var command = new SqlCommand(@"
                SELECT u.Id, u.UserName, u.Email, u.EmailConfirmed, u.PasswordHash, u.SecurityStamp, 
                       u.PhoneNumber, u.PhoneNumberConfirmed, u.TwoFactorEnabled, u.LockoutEnabled, 
                       u.AccessFailedCount, u.IsActive, u.entry_date, u.last_login_at, u.full_name_en, 
                       u.full_name_ar, u.first_name_en, u.first_name_ar, u.last_name_en, u.last_name_ar,
                       u.Phone, u.Mobile, u.date_of_birth, u.role_name
                FROM AspNetUsers u
                INNER JOIN AspNetUserLogins ul ON u.Id = ul.UserId
                WHERE ul.LoginProvider = @LoginProvider AND ul.ProviderKey = @ProviderKey", connection);

            command.Parameters.AddWithValue("@LoginProvider", loginProvider);
            command.Parameters.AddWithValue("@ProviderKey", providerKey);

            using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                return MapUserFromReader(reader);
            }
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding user by login: {LoginProvider}, {ProviderKey}", loginProvider, providerKey);
            return null;
        }
    }

    #endregion

    #region Helper Methods

    private ApplicationUser MapUserFromReader(SqlDataReader reader)
    {
        return new ApplicationUser
        {
            Id = GetStringValue(reader, "Id") ?? string.Empty,
            UserName = GetStringValue(reader, "UserName"),
            Email = GetStringValue(reader, "Email"),
            EmailConfirmed = GetBooleanValue(reader, "EmailConfirmed"),
            PasswordHash = GetStringValue(reader, "PasswordHash"),
            SecurityStamp = GetStringValue(reader, "SecurityStamp"),
            PhoneNumber = GetStringValue(reader, "PhoneNumber"),
            PhoneNumberConfirmed = GetBooleanValue(reader, "PhoneNumberConfirmed"),
            TwoFactorEnabled = GetBooleanValue(reader, "TwoFactorEnabled"),
            LockoutEnabled = GetBooleanValue(reader, "LockoutEnabled"),
            AccessFailedCount = GetInt32Value(reader, "AccessFailedCount"),
            IsActive = GetBooleanValue(reader, "IsActive"),
            CreatedAt = GetDateTimeValue(reader, "entry_date"),
            LastLoginAt = GetNullableDateTimeValue(reader, "last_login_at"),
            FullNameEn = GetStringValue(reader, "full_name_en"),
            FullNameAr = GetStringValue(reader, "full_name_ar"),
            FirstNameEn = GetStringValue(reader, "first_name_en"),
            FirstNameAr = GetStringValue(reader, "first_name_ar"),
            LastNameEn = GetStringValue(reader, "last_name_en"),
            LastNameAr = GetStringValue(reader, "last_name_ar"),
            Phone = GetStringValue(reader, "Phone"),
            Mobile = GetStringValue(reader, "Mobile"),
            DateOfBirth = GetNullableDateTimeValue(reader, "date_of_birth"),
            RoleName = GetStringValue(reader, "role_name")
        };
    }

    private bool GetBooleanValue(SqlDataReader reader, string columnName)
    {
        try
        {
            var ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return false;

            // Try to read as boolean first
            try
            {
                return reader.GetBoolean(ordinal);
            }
            catch (InvalidCastException)
            {
                // If that fails, try to read as integer
                try
                {
                    return reader.GetInt32(ordinal) == 1;
                }
                catch (InvalidCastException)
                {
                    // If both fail, try to read as string and parse
                    var stringValue = reader.GetString(ordinal);
                    return stringValue?.ToLower() == "true" || stringValue == "1";
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error reading boolean value for column {ColumnName}, defaulting to false", columnName);
            return false;
        }
    }

    private int GetInt32Value(SqlDataReader reader, string columnName)
    {
        try
        {
            var ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return 0;

            // Try to read as int32 first
            try
            {
                return reader.GetInt32(ordinal);
            }
            catch (InvalidCastException)
            {
                // If that fails, try to read as string and parse
                try
                {
                    var stringValue = reader.GetString(ordinal);
                    return int.Parse(stringValue);
                }
                catch
                {
                    // If parsing fails, try to read as boolean and convert
                    try
                    {
                        return reader.GetBoolean(ordinal) ? 1 : 0;
                    }
                    catch
                    {
                        return 0;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error reading int32 value for column {ColumnName}, defaulting to 0", columnName);
            return 0;
        }
    }

    private DateTime GetDateTimeValue(SqlDataReader reader, string columnName)
    {
        try
        {
            var ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return DateTime.MinValue;

            return reader.GetDateTime(ordinal);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error reading datetime value for column {ColumnName}, defaulting to MinValue", columnName);
            return DateTime.MinValue;
        }
    }

    private DateTime? GetNullableDateTimeValue(SqlDataReader reader, string columnName)
    {
        try
        {
            var ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return null;

            return reader.GetDateTime(ordinal);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error reading nullable datetime value for column {ColumnName}, defaulting to null", columnName);
            return null;
        }
    }

    private string? GetStringValue(SqlDataReader reader, string columnName)
    {
        try
        {
            var ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return null;

            return reader.GetString(ordinal);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error reading string value for column {ColumnName}, defaulting to null", columnName);
            return null;
        }
    }

    #endregion

    #region IDisposable

    public void Dispose()
    {
        // Nothing to dispose
    }

    #endregion
}

/// <summary>
/// Custom IQueryable implementation for ApplicationUser that provides LINQ support
/// by translating common operations to SQL queries
/// </summary>
public class CustomUserQueryable : IQueryable<ApplicationUser>
{
    private readonly string _connectionString;
    private readonly ILogger _logger;

    public CustomUserQueryable(string connectionString, ILogger logger)
    {
        _connectionString = connectionString ?? throw new ArgumentNullException(nameof(connectionString));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        Provider = new CustomUserQueryProvider(connectionString, logger);
        Expression = Expression.Constant(this);
    }

    public CustomUserQueryable(IQueryProvider provider, Expression expression)
    {
        Provider = provider ?? throw new ArgumentNullException(nameof(provider));
        Expression = expression ?? throw new ArgumentNullException(nameof(expression));
        _connectionString = string.Empty; // Not used in this constructor
        _logger = null!; // Not used in this constructor
    }

    public Type ElementType => typeof(ApplicationUser);
    public Expression Expression { get; }
    public IQueryProvider Provider { get; }

    public IEnumerator<ApplicationUser> GetEnumerator()
    {
        return Provider.Execute<IEnumerable<ApplicationUser>>(Expression).GetEnumerator();
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}

/// <summary>
/// Custom query provider that translates LINQ expressions to SQL queries
/// </summary>
public class CustomUserQueryProvider : IQueryProvider, IAsyncQueryProvider
{
    private readonly string _connectionString;
    private readonly ILogger _logger;

    public CustomUserQueryProvider(string connectionString, ILogger logger)
    {
        _connectionString = connectionString;
        _logger = logger;
    }

    public IQueryable CreateQuery(Expression expression)
    {
        return new CustomUserQueryable(this, expression);
    }

    public IQueryable<TElement> CreateQuery<TElement>(Expression expression)
    {
        return new CustomUserQueryable(this, expression) as IQueryable<TElement> ?? throw new InvalidOperationException("Failed to create query");
    }

    public object Execute(Expression expression)
    {
        return Execute<ApplicationUser>(expression);
    }

    public TResult Execute<TResult>(Expression expression)
    {
        // Handle common LINQ operations
        if (expression is MethodCallExpression methodCall)
        {
            if (methodCall.Method.Name == "FirstOrDefault" || methodCall.Method.Name == "FirstOrDefaultAsync")
            {
                return ExecuteFirstOrDefault<TResult>(methodCall);
            }
            if (methodCall.Method.Name == "Where")
            {
                return ExecuteWhere<TResult>(methodCall);
            }
            if (methodCall.Method.Name == "Any")
            {
                return ExecuteAny<TResult>(methodCall);
            }
        }

        // For other operations, fall back to loading all users and applying the expression
        return ExecuteFallback<TResult>(expression);
    }

    public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("ExecuteAsync called with expression type: {ExpressionType}", expression.GetType().Name);

            // Handle async LINQ operations
            if (expression is MethodCallExpression methodCall)
            {
                _logger.LogDebug("Method call: {MethodName}", methodCall.Method.Name);

                if (methodCall.Method.Name == "FirstOrDefaultAsync")
                {
                    return ExecuteFirstOrDefaultAsync<TResult>(methodCall, cancellationToken).Result;
                }
                if (methodCall.Method.Name == "AnyAsync")
                {
                    return ExecuteAnyAsync<TResult>(methodCall, cancellationToken).Result;
                }
                if (methodCall.Method.Name == "CountAsync")
                {
                    return ExecuteCountAsync<TResult>(methodCall, cancellationToken).Result;
                }
                if (methodCall.Method.Name == "ToListAsync")
                {
                    return ExecuteToListAsync<TResult>(methodCall, cancellationToken).Result;
                }
            }

            // For other operations, fall back to synchronous execution
            return Execute<TResult>(expression);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in ExecuteAsync");
            return default(TResult)!;
        }
    }

    private TResult ExecuteFirstOrDefault<TResult>(MethodCallExpression methodCall)
    {
        var whereExpression = methodCall.Arguments[0] as MethodCallExpression;
        if (whereExpression?.Method.Name == "Where")
        {
            var predicate = ExtractPredicate(whereExpression);
            var user = FindUserByPredicate(predicate).Result;
            return (TResult)(object?)user!;
        }
        return default(TResult)!;
    }

    private TResult ExecuteWhere<TResult>(MethodCallExpression methodCall)
    {
        // For Where operations, we'll return a new queryable with the filter applied
        return (TResult)(object)new CustomUserQueryable(this, methodCall);
    }

    private TResult ExecuteAny<TResult>(MethodCallExpression methodCall)
    {
        var whereExpression = methodCall.Arguments[0] as MethodCallExpression;
        if (whereExpression?.Method.Name == "Where")
        {
            var predicate = ExtractPredicate(whereExpression);
            var user = FindUserByPredicate(predicate).Result;
            return (TResult)(object)(user != null);
        }
        return (TResult)(object)false;
    }

    private TResult ExecuteFallback<TResult>(Expression expression)
    {
        // Load all users and apply the expression in memory
        var allUsers = LoadAllUsers().Result;
        var queryable = allUsers.AsQueryable();
        var compiled = Expression.Lambda(expression, Expression.Parameter(typeof(IQueryable<ApplicationUser>))).Compile();
        return (TResult)(compiled.DynamicInvoke(queryable) ?? throw new InvalidOperationException("Expression execution returned null"));
    }

    private async Task<List<ApplicationUser>> LoadAllUsers()
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            var command = new SqlCommand(@"
                SELECT Id, UserName, Email, EmailConfirmed, PasswordHash, SecurityStamp, 
                       PhoneNumber, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, 
                       AccessFailedCount, IsActive, entry_date, last_login_at, full_name_en, 
                       full_name_ar, first_name_en, first_name_ar, last_name_en, last_name_ar,
                       Phone, Mobile, date_of_birth, role_name,
                       google_user_id, apple_id, is_google_user, is_apple_user, is_deleted
                FROM AspNetUsers", connection);

            var users = new List<ApplicationUser>();
            using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                users.Add(MapUserFromReader(reader));
            }
            return users;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading all users");
            return new List<ApplicationUser>();
        }
    }

    private async Task<ApplicationUser?> FindUserByPredicate(Func<ApplicationUser, bool> predicate)
    {
        var allUsers = await LoadAllUsers();
        return allUsers.FirstOrDefault(predicate);
    }

    private Func<ApplicationUser, bool> ExtractPredicate(MethodCallExpression whereExpression)
    {
        try
        {
            // Get the lambda expression from the Where clause
            var lambda = whereExpression.Arguments[1] as LambdaExpression;
            if (lambda == null)
            {
                _logger.LogWarning("Could not extract lambda expression from Where clause");
                return u => true;
            }

            // Compile the lambda expression to a delegate
            var compiled = lambda.Compile();
            if (compiled is Func<ApplicationUser, bool> predicate)
            {
                return predicate;
            }

            _logger.LogWarning("Lambda expression could not be compiled to Func<ApplicationUser, bool>");
            return u => true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error extracting predicate from expression");
            return u => true;
        }
    }

    private async Task<TResult> ExecuteFirstOrDefaultAsync<TResult>(MethodCallExpression methodCall, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogDebug("ExecuteFirstOrDefaultAsync called with {ArgumentCount} arguments", methodCall.Arguments.Count);

            // Check if this is a FirstOrDefaultAsync with a Where clause
            var whereExpression = methodCall.Arguments[0] as MethodCallExpression;
            if (whereExpression?.Method.Name == "Where")
            {
                _logger.LogDebug("Found Where clause, extracting predicate");
                var predicate = ExtractPredicate(whereExpression);
                var user = await FindUserByPredicateAsync(predicate, cancellationToken);
                return (TResult)(object?)user!;
            }

            // Check if the first argument is a lambda expression (direct predicate)
            if (methodCall.Arguments.Count > 0 && methodCall.Arguments[0] is LambdaExpression lambda)
            {
                _logger.LogDebug("Found direct lambda expression");
                var predicate = lambda.Compile() as Func<ApplicationUser, bool>;
                if (predicate != null)
                {
                    var user = await FindUserByPredicateAsync(predicate, cancellationToken);
                    return (TResult)(object?)user!;
                }
            }

            // If no Where clause or predicate, just return the first user
            _logger.LogDebug("No predicate found, returning first user");
            var allUsers = await LoadAllUsersAsync(cancellationToken);
            var firstUser = allUsers.FirstOrDefault();
            return (TResult)(object?)firstUser!;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing FirstOrDefaultAsync");
            return default(TResult)!;
        }
    }

    private async Task<TResult> ExecuteAnyAsync<TResult>(MethodCallExpression methodCall, CancellationToken cancellationToken)
    {
        var whereExpression = methodCall.Arguments[0] as MethodCallExpression;
        if (whereExpression?.Method.Name == "Where")
        {
            var predicate = ExtractPredicate(whereExpression);
            var user = await FindUserByPredicateAsync(predicate, cancellationToken);
            return (TResult)(object)(user != null);
        }
        return (TResult)(object)false;
    }

    private async Task<TResult> ExecuteCountAsync<TResult>(MethodCallExpression methodCall, CancellationToken cancellationToken)
    {
        var whereExpression = methodCall.Arguments[0] as MethodCallExpression;
        if (whereExpression?.Method.Name == "Where")
        {
            var predicate = ExtractPredicate(whereExpression);
            var users = await LoadAllUsersAsync(cancellationToken);
            var count = users.Count(predicate);
            return (TResult)(object)count;
        }
        var allUsers = await LoadAllUsersAsync(cancellationToken);
        return (TResult)(object)allUsers.Count;
    }

    private async Task<TResult> ExecuteToListAsync<TResult>(MethodCallExpression methodCall, CancellationToken cancellationToken)
    {
        var whereExpression = methodCall.Arguments[0] as MethodCallExpression;
        if (whereExpression?.Method.Name == "Where")
        {
            var predicate = ExtractPredicate(whereExpression);
            var users = await LoadAllUsersAsync(cancellationToken);
            var filteredUsers = users.Where(predicate).ToList();
            return (TResult)(object)filteredUsers;
        }
        var allUsers = await LoadAllUsersAsync(cancellationToken);
        return (TResult)(object)allUsers;
    }

    private async Task<ApplicationUser?> FindUserByPredicateAsync(Func<ApplicationUser, bool> predicate, CancellationToken cancellationToken)
    {
        var allUsers = await LoadAllUsersAsync(cancellationToken);
        return allUsers.FirstOrDefault(predicate);
    }

    private async Task<List<ApplicationUser>> LoadAllUsersAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            var command = new SqlCommand(@"
                SELECT Id, UserName, Email, EmailConfirmed, PasswordHash, SecurityStamp, 
                       PhoneNumber, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, 
                       AccessFailedCount, IsActive, entry_date, last_login_at, full_name_en, 
                       full_name_ar, first_name_en, first_name_ar, last_name_en, last_name_ar,
                       Phone, Mobile, date_of_birth, role_name,
                       google_user_id, apple_id, is_google_user, is_apple_user, is_deleted
                FROM AspNetUsers", connection);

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
            _logger.LogError(ex, "Error loading all users");
            return new List<ApplicationUser>();
        }
    }

    private ApplicationUser MapUserFromReader(SqlDataReader reader)
    {
        return new ApplicationUser
        {
            Id = GetStringValue(reader, "Id") ?? string.Empty,
            UserName = GetStringValue(reader, "UserName"),
            Email = GetStringValue(reader, "Email"),
            EmailConfirmed = GetBooleanValue(reader, "EmailConfirmed"),
            PasswordHash = GetStringValue(reader, "PasswordHash"),
            SecurityStamp = GetStringValue(reader, "SecurityStamp"),
            PhoneNumber = GetStringValue(reader, "PhoneNumber"),
            PhoneNumberConfirmed = GetBooleanValue(reader, "PhoneNumberConfirmed"),
            TwoFactorEnabled = GetBooleanValue(reader, "TwoFactorEnabled"),
            LockoutEnabled = GetBooleanValue(reader, "LockoutEnabled"),
            AccessFailedCount = GetInt32Value(reader, "AccessFailedCount"),
            IsActive = GetBooleanValue(reader, "IsActive"),
            CreatedAt = GetDateTimeValue(reader, "entry_date"),
            LastLoginAt = GetNullableDateTimeValue(reader, "last_login_at"),
            FullNameEn = GetStringValue(reader, "full_name_en"),
            FullNameAr = GetStringValue(reader, "full_name_ar"),
            FirstNameEn = GetStringValue(reader, "first_name_en"),
            FirstNameAr = GetStringValue(reader, "first_name_ar"),
            LastNameEn = GetStringValue(reader, "last_name_en"),
            LastNameAr = GetStringValue(reader, "last_name_ar"),
            GoogleUserId = GetStringValue(reader, "google_user_id"),
            AppleId = GetStringValue(reader, "apple_id"),
            IsGoogleUser = GetBooleanValue(reader, "is_google_user"),
            IsAppleUser = GetBooleanValue(reader, "is_apple_user"),
            IsDeleted = GetBooleanValue(reader, "is_deleted"),
            Phone = GetStringValue(reader, "Phone"),
            Mobile = GetStringValue(reader, "Mobile"),
            DateOfBirth = GetNullableDateTimeValue(reader, "date_of_birth"),
            RoleName = GetStringValue(reader, "role_name")
        };
    }

    private bool GetBooleanValue(SqlDataReader reader, string columnName)
    {
        try
        {
            var ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return false;

            // Try to read as boolean first
            try
            {
                return reader.GetBoolean(ordinal);
            }
            catch (InvalidCastException)
            {
                // If that fails, try to read as integer
                try
                {
                    return reader.GetInt32(ordinal) == 1;
                }
                catch (InvalidCastException)
                {
                    // If both fail, try to read as string and parse
                    var stringValue = reader.GetString(ordinal);
                    return stringValue?.ToLower() == "true" || stringValue == "1";
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error reading boolean value for column {ColumnName}, defaulting to false", columnName);
            return false;
        }
    }

    private int GetInt32Value(SqlDataReader reader, string columnName)
    {
        try
        {
            var ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return 0;

            // Try to read as int32 first
            try
            {
                return reader.GetInt32(ordinal);
            }
            catch (InvalidCastException)
            {
                // If that fails, try to read as string and parse
                try
                {
                    var stringValue = reader.GetString(ordinal);
                    return int.Parse(stringValue);
                }
                catch
                {
                    // If parsing fails, try to read as boolean and convert
                    try
                    {
                        return reader.GetBoolean(ordinal) ? 1 : 0;
                    }
                    catch
                    {
                        return 0;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error reading int32 value for column {ColumnName}, defaulting to 0", columnName);
            return 0;
        }
    }

    private DateTime GetDateTimeValue(SqlDataReader reader, string columnName)
    {
        try
        {
            var ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return DateTime.MinValue;

            return reader.GetDateTime(ordinal);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error reading datetime value for column {ColumnName}, defaulting to MinValue", columnName);
            return DateTime.MinValue;
        }
    }

    private DateTime? GetNullableDateTimeValue(SqlDataReader reader, string columnName)
    {
        try
        {
            var ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return null;

            return reader.GetDateTime(ordinal);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error reading nullable datetime value for column {ColumnName}, defaulting to null", columnName);
            return null;
        }
    }

    private string? GetStringValue(SqlDataReader reader, string columnName)
    {
        try
        {
            var ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return null;

            return reader.GetString(ordinal);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error reading string value for column {ColumnName}, defaulting to null", columnName);
            return null;
        }
    }
}
