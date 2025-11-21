using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using Rock_Rivals_BackEnd.Models.DTOs;
using Rock_Rivals_BackEnd.Models.Identity;
using Rock_Rivals_BackEnd.Services.Interfaces;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Google.Apis.Auth;
using System.Data.SqlClient;
using System.Diagnostics;

namespace Rock_Rivals_BackEnd.Services;

public class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AuthService> _logger;
    private readonly string _connectionString;
    private readonly IApplicationLogger? _appLogger;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IConfiguration configuration,
        ILogger<AuthService> logger,
        IApplicationLogger? appLogger = null)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _configuration = configuration;
        _logger = logger;
        _appLogger = appLogger;
        _connectionString = configuration.GetConnectionString("DefaultConnection")!;
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("AuthService", nameof(AuthService), nameof(LoginAsync), new Dictionary<string, object?> { ["email"] = request.Email }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var user = await FindUserByEmailAsync(request.Email);
            if (user == null || !user.IsActive)
            {
                _appLogger?.LogBranchDecision("AuthService", "UserValid", "No", new { email = request.Email, userExists = user != null, isActive = user?.IsActive }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogError("AuthService", "Invalid credentials in LoginAsync", new UnauthorizedAccessException("Invalid credentials"), new Dictionary<string, object?> { ["email"] = request.Email }, correlationId);
                }
                throw new UnauthorizedAccessException("Invalid credentials");
            }

            var result = await _signInManager.CheckPasswordSignInAsync(user, request.Password, false);
            if (!result.Succeeded)
            {
                _appLogger?.LogBranchDecision("AuthService", "PasswordValid", "No", new { email = request.Email }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogError("AuthService", "Invalid credentials in LoginAsync", new UnauthorizedAccessException("Invalid credentials"), new Dictionary<string, object?> { ["email"] = request.Email }, correlationId);
                }
                throw new UnauthorizedAccessException("Invalid credentials");
            }

            // Update last login
            user.LastLoginAt = DateTime.UtcNow;
            await _userManager.UpdateAsync(user);

            var token = await GenerateJwtTokenAsync(user);
            var refreshToken = GenerateRefreshToken();

            _logger.LogInformation("Generated refresh token: {RefreshToken}", refreshToken);

            // Store refresh token in database
            try
            {
                await StoreRefreshTokenAsync(user.Id, refreshToken);
                _logger.LogInformation("Successfully stored refresh token for user: {UserId}", user.Id);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to store refresh token for user: {UserId}", user.Id);
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogError("AuthService", "Failed to store refresh token", ex, new Dictionary<string, object?> { ["userId"] = user.Id }, correlationId);
                }
                // Continue with response even if storage fails
            }

            var response = new AuthResponse
            {
                Token = token,
                RefreshToken = refreshToken,
                ExpiresAt = DateTime.UtcNow.AddHours(24),
                User = new UserInfo
                {
                    Id = user.Id,
                    Email = user.Email!,
                    DisplayName = user.DisplayName ?? user.UserName!,
                    FirstName = user.FirstName,
                    CreatedAt = user.CreatedAt,
                    LastLoginAt = user.LastLoginAt,
                    Phone = user.Phone,
                    Mobile = user.Mobile,
                    DateOfBirth = user.DateOfBirth
                }
            };

            _logger.LogInformation("Returning AuthResponse with refresh token: {RefreshToken}", response.RefreshToken);
            
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("AuthService", nameof(AuthService), nameof(LoginAsync), new { userId = response.User.Id }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return response;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error during login for email: {Email}", request.Email);
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("AuthService", $"Exception in {nameof(LoginAsync)}", ex, new Dictionary<string, object?> { ["email"] = request.Email }, correlationId);
            }

            // Check if it's a database connection issue
            if (ex.Message.Contains("Data is Null") || ex.Message.Contains("Cannot open database"))
            {
                throw new InvalidOperationException("Database is not ready. Please run the create_identity_tables.sql script first.");
            }

            throw;
        }
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("AuthService", nameof(AuthService), nameof(RegisterAsync), new Dictionary<string, object?> { ["email"] = request.Email, ["displayName"] = request.DisplayName }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var existingUser = await FindUserByEmailAsync(request.Email);
            if (existingUser != null)
            {
                _appLogger?.LogBranchDecision("AuthService", "UserExists", "Yes", new { email = request.Email }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogError("AuthService", "User already exists in RegisterAsync", new InvalidOperationException("User with this email already exists"), new Dictionary<string, object?> { ["email"] = request.Email }, correlationId);
                }
                throw new InvalidOperationException("User with this email already exists");
            }

            var user = new ApplicationUser
            {
                UserName = request.Email,
                Email = request.Email,
                DisplayName = request.DisplayName,
                CreatedAt = DateTime.UtcNow,
                IsActive = true
            };

            var result = await _userManager.CreateAsync(user, request.Password);
            if (!result.Succeeded)
            {
                var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                _appLogger?.LogBranchDecision("AuthService", "UserCreation", "Failed", new { email = request.Email, errors }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogError("AuthService", "Registration failed", new InvalidOperationException($"Registration failed: {errors}"), new Dictionary<string, object?> { ["email"] = request.Email }, correlationId);
                }
                throw new InvalidOperationException($"Registration failed: {errors}");
            }

            var token = await GenerateJwtTokenAsync(user);
            var refreshToken = GenerateRefreshToken();

            _logger.LogInformation("Generated refresh token for registration: {RefreshToken}", refreshToken);

            // Store refresh token in database
            try
            {
                await StoreRefreshTokenAsync(user.Id, refreshToken);
                _logger.LogInformation("Successfully stored refresh token for new user: {UserId}", user.Id);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to store refresh token for new user: {UserId}", user.Id);
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogError("AuthService", "Failed to store refresh token", ex, new Dictionary<string, object?> { ["userId"] = user.Id }, correlationId);
                }
                // Continue with response even if storage fails
            }

            var response = new AuthResponse
            {
                Token = token,
                RefreshToken = refreshToken,
                ExpiresAt = DateTime.UtcNow.AddHours(24),
                User = new UserInfo
                {
                    Id = user.Id,
                    Email = user.Email!,
                    DisplayName = user.DisplayName,
                    FirstName = user.FirstName,
                    CreatedAt = user.CreatedAt,
                    LastLoginAt = null,
                    Phone = user.Phone,
                    Mobile = user.Mobile,
                    DateOfBirth = user.DateOfBirth
                }
            };

            _logger.LogInformation("Returning registration AuthResponse with refresh token: {RefreshToken}", response.RefreshToken);
            
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("AuthService", nameof(AuthService), nameof(RegisterAsync), new { userId = response.User.Id }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return response;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error during registration for email: {Email}", request.Email);
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("AuthService", $"Exception in {nameof(RegisterAsync)}", ex, new Dictionary<string, object?> { ["email"] = request.Email }, correlationId);
            }

            // Check if it's a database connection issue
            if (ex.Message.Contains("Data is Null") || ex.Message.Contains("Cannot open database"))
            {
                throw new InvalidOperationException("Database is not ready. Please run the create_identity_tables.sql script first.");
            }

            throw;
        }
    }

    public async Task<AuthResponse> RefreshTokenAsync(string refreshToken)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("AuthService", nameof(AuthService), nameof(RefreshTokenAsync), null, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            if (string.IsNullOrWhiteSpace(refreshToken))
            {
                _appLogger?.LogBranchDecision("AuthService", "RefreshTokenValid", "Empty", null, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogError("AuthService", "Refresh token is required", new UnauthorizedAccessException("Refresh token is required"), null, correlationId);
                }
                throw new UnauthorizedAccessException("Refresh token is required");
            }

            // Find the user by refresh token
            var user = await FindUserByRefreshTokenAsync(refreshToken);
            if (user == null || !user.IsActive)
            {
                _appLogger?.LogBranchDecision("AuthService", "UserValid", "No", new { userExists = user != null, isActive = user?.IsActive }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogError("AuthService", "Invalid refresh token", new UnauthorizedAccessException("Invalid refresh token"), null, correlationId);
                }
                throw new UnauthorizedAccessException("Invalid refresh token");
            }

            // Generate new tokens
            var newToken = await GenerateJwtTokenAsync(user);
            var newRefreshToken = GenerateRefreshToken();

            // Store the new refresh token and remove the old one
            await StoreRefreshTokenAsync(user.Id, newRefreshToken);
            await RemoveRefreshTokenAsync(refreshToken);

            // Update last login
            user.LastLoginAt = DateTime.UtcNow;
            await _userManager.UpdateAsync(user);

            var response = new AuthResponse
            {
                Token = newToken,
                RefreshToken = newRefreshToken,
                ExpiresAt = DateTime.UtcNow.AddHours(24),
                User = new UserInfo
                {
                    Id = user.Id,
                    Email = user.Email!,
                    DisplayName = user.DisplayName ?? user.UserName!,
                    FirstName = user.FirstName,
                    CreatedAt = user.CreatedAt,
                    LastLoginAt = user.LastLoginAt,
                    Phone = user.Phone,
                    Mobile = user.Mobile,
                    DateOfBirth = user.DateOfBirth
                }
            };

            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("AuthService", nameof(AuthService), nameof(RefreshTokenAsync), new { userId = response.User.Id }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return response;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error during token refresh");
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("AuthService", $"Exception in {nameof(RefreshTokenAsync)}", ex, null, correlationId);
            }
            throw;
        }
    }

    public async Task LogoutAsync(string userId)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("AuthService", nameof(AuthService), nameof(LogoutAsync), new Dictionary<string, object?> { ["userId"] = userId }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            // Remove refresh token from database
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            var command = new SqlCommand(@"
                UPDATE AspNetUsers 
                SET refresh_token = NULL, 
                    refresh_token_expiry_time = NULL
                WHERE Id = @UserId", connection);
            command.Parameters.AddWithValue("@UserId", userId);
            await command.ExecuteNonQueryAsync();

            _logger.LogInformation("User {UserId} logged out and refresh token removed", userId);
            
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("AuthService", nameof(AuthService), nameof(LogoutAsync), new { success = true }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error during logout for user: {UserId}", userId);
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("AuthService", $"Exception in {nameof(LogoutAsync)}", ex, new Dictionary<string, object?> { ["userId"] = userId }, correlationId);
            }
            // Don't throw here as logout should succeed even if token removal fails
        }
    }

    public async Task<UserInfo?> GetUserByIdAsync(string userId)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("AuthService", nameof(AuthService), nameof(GetUserByIdAsync), new Dictionary<string, object?> { ["userId"] = userId }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null || !user.IsActive)
            {
                _appLogger?.LogBranchDecision("AuthService", "UserFound", "No", new { userId, userExists = user != null, isActive = user?.IsActive }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("AuthService", nameof(AuthService), nameof(GetUserByIdAsync), null, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return null;
            }

            var result = new UserInfo
            {
                Id = user.Id,
                Email = user.Email!,
                DisplayName = user.DisplayName ?? user.UserName!,
                CreatedAt = user.CreatedAt,
                LastLoginAt = user.LastLoginAt,
                Phone = user.Phone,
                Mobile = user.Mobile,
                DateOfBirth = user.DateOfBirth
            };

            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("AuthService", nameof(AuthService), nameof(GetUserByIdAsync), new { userId = result.Id }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return result;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error getting user by ID: {UserId}", userId);
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("AuthService", $"Exception in {nameof(GetUserByIdAsync)}", ex, new Dictionary<string, object?> { ["userId"] = userId }, correlationId);
            }
            return null;
        }
    }

    public async Task<UserInfo?> GetUserByEmailAsync(string email)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("AuthService", nameof(AuthService), nameof(GetUserByEmailAsync), new Dictionary<string, object?> { ["email"] = email }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var user = await FindUserByEmailAsync(email);
            if (user == null || !user.IsActive)
            {
                _appLogger?.LogBranchDecision("AuthService", "UserFound", "No", new { email, userExists = user != null, isActive = user?.IsActive }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("AuthService", nameof(AuthService), nameof(GetUserByEmailAsync), null, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return null;
            }

            var result = new UserInfo
            {
                Id = user.Id,
                Email = user.Email!,
                DisplayName = user.DisplayName ?? user.UserName!,
                CreatedAt = user.CreatedAt,
                LastLoginAt = user.LastLoginAt,
                Phone = user.Phone,
                Mobile = user.Mobile,
                DateOfBirth = user.DateOfBirth
            };

            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("AuthService", nameof(AuthService), nameof(GetUserByEmailAsync), new { userId = result.Id }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return result;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error getting user by email: {Email}", email);
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("AuthService", $"Exception in {nameof(GetUserByEmailAsync)}", ex, new Dictionary<string, object?> { ["email"] = email }, correlationId);
            }
            return null;
        }
    }

    public async Task<string> GenerateJwtTokenAsync(ApplicationUser user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Email, user.Email!),
            new(ClaimTypes.Name, user.DisplayName ?? user.UserName!),
            new("display_name", user.DisplayName ?? user.UserName!),
            new("first_name", user.FirstName ?? "")
        };

        var roles = await _userManager.GetRolesAsync(user);
        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"],
            audience: _configuration["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddHours(24),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public async Task<AuthResponse> GoogleTokenLoginAsync(string idToken)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(idToken))
            {
                throw new ArgumentException("Google ID token is required.");
            }

            // Validate Google ID token
            GoogleJsonWebSignature.Payload validPayload;
            try
            {
                validPayload = await GoogleJsonWebSignature.ValidateAsync(idToken);
            }
            catch (InvalidJwtException ex)
            {
                _logger.LogWarning("Invalid Google ID token: {Error}", ex.Message);
                throw new UnauthorizedAccessException("Invalid Google ID token.");
            }

            // Check if user exists by Google ID first (primary search)
            var user = await FindUserByGoogleIdAsync(validPayload.Subject);

            // If not found by Google ID, search by email
            if (user == null)
            {
                user = await FindUserByEmailAsync(validPayload.Email);
            }

            if (user == null)
            {
                // Register new user
                user = new ApplicationUser
                {
                    UserName = validPayload.Email,
                    Email = validPayload.Email,
                    DisplayName = validPayload.Name ?? "Google User",
                    FirstName = validPayload.GivenName ?? "",
                    LastName = validPayload.FamilyName ?? "",
                    FullNameEn = validPayload.Name ?? "Google User",
                    FullNameAr = validPayload.Name ?? "Google User",
                    FirstNameEn = validPayload.GivenName ?? "",
                    FirstNameAr = validPayload.GivenName ?? "",
                    LastNameEn = validPayload.FamilyName ?? "",
                    LastNameAr = validPayload.FamilyName ?? "",
                    ShippingName = validPayload.Name ?? "Google User",
                    IsGoogleUser = true,
                    GoogleUserId = validPayload.Subject,
                    EmailConfirmed = true,
                    EntryDate = DateTime.UtcNow,
                    RoleName = "Registered",
                    IsApproved = true,
                    IsDataCompleted = false,
                    CountryId = 222, // Default country ID
                    ShippingCountryId = 222,
                    IsActive = true
                };

                var createResult = await _userManager.CreateAsync(user);
                if (!createResult.Succeeded)
                {
                    var errors = string.Join(", ", createResult.Errors.Select(e => e.Description));
                    _logger.LogError("Google user creation failed: {Errors}", errors);
                    throw new InvalidOperationException($"User creation failed: {errors}");
                }

                // Assign "Registered" role to new user
                var roleResult = await _userManager.AddToRoleAsync(user, "Registered");
                if (!roleResult.Succeeded)
                {
                    var errors = string.Join(", ", roleResult.Errors.Select(e => e.Description));
                    _logger.LogWarning("Failed to assign 'Registered' role to new Google user: {Errors}", errors);
                    // Continue even if role assignment fails - user is still created
                }
                else
                {
                    _logger.LogInformation("Successfully assigned 'Registered' role to new Google user: {UserId}", user.Id);
                }

                // Add Google login provider
                var addLoginResult = await _userManager.AddLoginAsync(user,
                    new UserLoginInfo("Google", validPayload.Subject, "Google"));

                if (!addLoginResult.Succeeded)
                {
                    _logger.LogWarning("Failed to add Google login: {Errors}",
                        string.Join(", ", addLoginResult.Errors.Select(e => e.Description)));
                }
            }
            else
            {
                // Update existing user if needed
                bool updated = false;

                if (string.IsNullOrEmpty(user.GoogleUserId))
                {
                    user.GoogleUserId = validPayload.Subject;
                    user.IsGoogleUser = true;
                    updated = true;
                }

                // Update full_name_en if it's empty (matching old code logic)
                if (string.IsNullOrEmpty(user.FullNameEn))
                {
                    user.DisplayName = validPayload.Name ?? "Google User";
                    user.FullNameEn = validPayload.Name ?? "Google User";
                    user.FullNameAr = validPayload.Name ?? "Google User";
                    user.ShippingName = validPayload.Name ?? "Google User";
                    updated = true;
                }

                if (string.IsNullOrEmpty(user.FirstName) && !string.IsNullOrEmpty(validPayload.GivenName))
                {
                    user.FirstName = validPayload.GivenName;
                    user.FirstNameEn = validPayload.GivenName;
                    user.FirstNameAr = validPayload.GivenName;
                    updated = true;
                }

                if (string.IsNullOrEmpty(user.LastName) && !string.IsNullOrEmpty(validPayload.FamilyName))
                {
                    user.LastName = validPayload.FamilyName;
                    user.LastNameEn = validPayload.FamilyName;
                    user.LastNameAr = validPayload.FamilyName;
                    updated = true;
                }

                // Update country_id if it's null or 0
                if (user.CountryId == null || user.CountryId == 0)
                {
                    user.CountryId = 222;
                    user.ShippingCountryId = 222;
                    updated = true;
                }

                if (updated)
                {
                    var updateResult = await _userManager.UpdateAsync(user);
                    if (!updateResult.Succeeded)
                    {
                        var errors = string.Join(", ", updateResult.Errors.Select(e => e.Description));
                        _logger.LogError("User update failed: {Errors}", errors);
                        throw new InvalidOperationException($"User update failed: {errors}");
                    }
                }
            }

            // Check if user is approved/active
            if (!user.IsApproved || !user.IsActive)
            {
                throw new UnauthorizedAccessException("Account is not approved or active.");
            }

            // Generate JWT token
            var token = await GenerateJwtTokenAsync(user);
            var refreshToken = GenerateRefreshToken();

            // Store refresh token in database
            await StoreRefreshTokenAsync(user.Id, refreshToken);

            // Update last login
            user.LastLoginAt = DateTime.UtcNow;
            await _userManager.UpdateAsync(user);

            return new AuthResponse
            {
                Token = token,
                RefreshToken = refreshToken,
                ExpiresAt = DateTime.UtcNow.AddHours(24),
                User = new UserInfo
                {
                    Id = user.Id,
                    Email = user.Email!,
                    DisplayName = user.DisplayName ?? user.UserName!,
                    FirstName = user.FirstName,
                    CreatedAt = user.CreatedAt,
                    LastLoginAt = user.LastLoginAt,
                    Phone = user.Phone,
                    Mobile = user.Mobile,
                    DateOfBirth = user.DateOfBirth
                }
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in Google token login");
            throw;
        }
    }

    public async Task<AuthResponse> AppleTokenLoginAsync(string idToken)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(idToken))
            {
                throw new ArgumentException("Apple ID token is required.");
            }

            // Parse and validate Apple ID token
            var handler = new JwtSecurityTokenHandler();
            var jsonToken = handler.ReadToken(idToken) as JwtSecurityToken;

            if (jsonToken == null)
            {
                throw new UnauthorizedAccessException("Invalid Apple ID token format.");
            }

            var appleUserId = jsonToken.Claims.FirstOrDefault(c => c.Type == "sub")?.Value;
            var email = jsonToken.Claims.FirstOrDefault(c => c.Type == "email")?.Value;
            var emailVerified = jsonToken.Claims.FirstOrDefault(c => c.Type == "email_verified")?.Value == "true";

            if (string.IsNullOrEmpty(appleUserId))
            {
                throw new UnauthorizedAccessException("Could not retrieve Apple user ID from token.");
            }

            ApplicationUser? user = null;

            // First try to find by Apple ID
            user = await FindUserByAppleIdAsync(appleUserId);

            // If not found and email is available, try to find by email
            if (user == null && !string.IsNullOrEmpty(email))
            {
                user = await FindUserByEmailAsync(email);
            }

            if (user == null)
            {
                // Register new user
                string userNameToUse = email ?? $"apple_user_{Guid.NewGuid().ToString().Substring(0, 8)}";

                user = new ApplicationUser
                {
                    UserName = userNameToUse,
                    Email = email,
                    DisplayName = "Apple User",
                    FullNameEn = "Apple User",
                    FullNameAr = "Apple User",
                    ShippingName = "Apple User",
                    IsAppleUser = true,
                    AppleId = appleUserId,
                    EmailConfirmed = emailVerified,
                    EntryDate = DateTime.UtcNow,
                    RoleName = "Registered",
                    IsApproved = true,
                    IsDataCompleted = false,
                    CountryId = 222,
                    ShippingCountryId = 222,
                    IsActive = true
                };

                var createResult = await _userManager.CreateAsync(user);
                if (!createResult.Succeeded)
                {
                    var errors = string.Join(", ", createResult.Errors.Select(e => e.Description));
                    _logger.LogError("Apple user creation failed: {Errors}", errors);
                    throw new InvalidOperationException($"Apple user creation failed: {errors}");
                }

                // Add Apple login provider
                var addLoginResult = await _userManager.AddLoginAsync(user,
                    new UserLoginInfo("Apple", appleUserId, "Apple"));

                if (!addLoginResult.Succeeded)
                {
                    _logger.LogWarning("Failed to add Apple login: {Errors}",
                        string.Join(", ", addLoginResult.Errors.Select(e => e.Description)));
                }
            }
            else
            {
                // Update existing user if needed
                bool userUpdated = false;

                if (string.IsNullOrEmpty(user.AppleId))
                {
                    user.AppleId = appleUserId;
                    user.IsAppleUser = true;
                    userUpdated = true;
                }

                if (!string.IsNullOrEmpty(email) && user.Email != email && emailVerified)
                {
                    user.Email = email;
                    user.EmailConfirmed = true;
                    userUpdated = true;
                }

                if (userUpdated)
                {
                    var updateResult = await _userManager.UpdateAsync(user);
                    if (!updateResult.Succeeded)
                    {
                        var errors = string.Join(", ", updateResult.Errors.Select(e => e.Description));
                        _logger.LogError("User update failed: {Errors}", errors);
                        throw new InvalidOperationException($"User update failed: {errors}");
                    }
                }

                // Add Apple login if not already present
                var existingLogins = await _userManager.GetLoginsAsync(user);
                if (!existingLogins.Any(l => l.LoginProvider == "Apple" && l.ProviderKey == appleUserId))
                {
                    var addLoginResult = await _userManager.AddLoginAsync(user,
                        new UserLoginInfo("Apple", appleUserId, "Apple"));
                    if (!addLoginResult.Succeeded)
                    {
                        _logger.LogWarning("Failed to link Apple login to existing user: {Errors}",
                            string.Join(", ", addLoginResult.Errors.Select(e => e.Description)));
                    }
                }
            }

            // Check if user is approved/active
            if (!user.IsApproved || !user.IsActive)
            {
                throw new UnauthorizedAccessException("Account is not approved or active.");
            }

            // Generate JWT token
            var token = await GenerateJwtTokenAsync(user);
            var refreshToken = GenerateRefreshToken();

            // Store refresh token in database
            await StoreRefreshTokenAsync(user.Id, refreshToken);

            // Update last login
            user.LastLoginAt = DateTime.UtcNow;
            await _userManager.UpdateAsync(user);

            return new AuthResponse
            {
                Token = token,
                RefreshToken = refreshToken,
                ExpiresAt = DateTime.UtcNow.AddHours(24),
                User = new UserInfo
                {
                    Id = user.Id,
                    Email = user.Email!,
                    DisplayName = user.DisplayName ?? user.UserName!,
                    FirstName = user.FirstName,
                    CreatedAt = user.CreatedAt,
                    LastLoginAt = user.LastLoginAt,
                    Phone = user.Phone,
                    Mobile = user.Mobile,
                    DateOfBirth = user.DateOfBirth
                }
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in Apple token login");
            throw;
        }
    }

    private async Task<ApplicationUser?> FindUserByGoogleIdAsync(string googleUserId)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(googleUserId))
            {
                _logger.LogWarning("FindUserByGoogleIdAsync called with null or empty GoogleUserId");
                return null;
            }

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            _logger.LogInformation("Searching for user with GoogleUserId: {GoogleUserId}", googleUserId);

            // First, try to find without is_deleted filter to see if records exist
            var testCommand = new SqlCommand(@"
                SELECT TOP 1 Id, Email, google_user_id, is_deleted
                FROM AspNetUsers 
                WHERE google_user_id = @GoogleUserId", connection);
            testCommand.Parameters.AddWithValue("@GoogleUserId", googleUserId.Trim());

            using (var testReader = await testCommand.ExecuteReaderAsync())
            {
                if (await testReader.ReadAsync())
                {
                    var testId = GetStringValue(testReader, "Id");
                    var testEmail = GetStringValue(testReader, "Email");
                    var testGoogleId = GetStringValue(testReader, "google_user_id");
                    var testIsDeleted = GetBooleanValue(testReader, "is_deleted");
                    _logger.LogInformation("TEST: Found record - Id: {Id}, Email: {Email}, GoogleId: {GoogleId}, IsDeleted: {IsDeleted}",
                        testId, testEmail, testGoogleId, testIsDeleted);
                }
                else
                {
                    _logger.LogWarning("TEST: No records found with GoogleUserId: {GoogleUserId} (ignoring is_deleted)", googleUserId);
                }
            }

            // Now try the actual query with is_deleted filter
            var command = new SqlCommand(@"
                SELECT Id, UserName, Email, EmailConfirmed, PasswordHash, SecurityStamp, 
                       PhoneNumber, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, 
                       AccessFailedCount, IsActive, entry_date, last_login_at, full_name_en, 
                       full_name_ar, first_name_en, first_name_ar, last_name_en, last_name_ar,
                       google_user_id, apple_id, is_google_user, is_apple_user, is_deleted,
                       Phone, Mobile, date_of_birth, role_name
                FROM AspNetUsers 
                WHERE google_user_id = @GoogleUserId 
                  AND (is_deleted = 0 OR is_deleted IS NULL)", connection);
            command.Parameters.AddWithValue("@GoogleUserId", googleUserId.Trim());

            using var reader = await command.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                var user = MapUserFromReader(reader);
                _logger.LogInformation("Found user with GoogleUserId: {GoogleUserId}, UserId: {UserId}, Email: {Email}",
                    googleUserId, user.Id, user.Email);
                return user;
            }

            _logger.LogWarning("No active user found with GoogleUserId: {GoogleUserId} (after is_deleted filter)", googleUserId);

            // If no active user found, try to get ANY user (even deleted) to see what's happening
            var anyUserCommand = new SqlCommand(@"
                SELECT TOP 1 Id, Email, google_user_id, is_deleted
                FROM AspNetUsers 
                WHERE google_user_id = @GoogleUserId", connection);
            anyUserCommand.Parameters.AddWithValue("@GoogleUserId", googleUserId.Trim());

            using (var anyReader = await anyUserCommand.ExecuteReaderAsync())
            {
                if (await anyReader.ReadAsync())
                {
                    var anyId = GetStringValue(anyReader, "Id");
                    var anyEmail = GetStringValue(anyReader, "Email");
                    var anyIsDeleted = GetBooleanValue(anyReader, "is_deleted");
                    _logger.LogWarning("Found deleted user - Id: {Id}, Email: {Email}, IsDeleted: {IsDeleted}. Consider updating existing user instead of creating new one.",
                        anyId, anyEmail, anyIsDeleted);
                }
            }

            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding user by Google ID: {GoogleUserId}", googleUserId);
            return null;
        }
    }

    private async Task<ApplicationUser?> FindUserByAppleIdAsync(string appleId)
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
                       google_user_id, apple_id, is_google_user, is_apple_user, is_deleted,
                       Phone, Mobile, date_of_birth, role_name
                FROM AspNetUsers 
                WHERE apple_id = @AppleId AND (is_deleted = 0 OR is_deleted IS NULL)", connection);
            command.Parameters.AddWithValue("@AppleId", appleId);

            using var reader = await command.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return MapUserFromReader(reader);
            }
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding user by Apple ID: {AppleId}", appleId);
            return null;
        }
    }

    private async Task<ApplicationUser?> FindUserByEmailAsync(string email)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                _logger.LogWarning("FindUserByEmailAsync called with null or empty email");
                return null;
            }

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            _logger.LogInformation("Searching for user with Email: {Email}", email);

            // First, try to find without is_deleted filter to see if records exist
            var testCommand = new SqlCommand(@"
                SELECT TOP 1 Id, Email, google_user_id, is_deleted
                FROM AspNetUsers 
                WHERE Email = @Email", connection);
            testCommand.Parameters.AddWithValue("@Email", email.Trim());

            using (var testReader = await testCommand.ExecuteReaderAsync())
            {
                if (await testReader.ReadAsync())
                {
                    var testId = GetStringValue(testReader, "Id");
                    var testEmail = GetStringValue(testReader, "Email");
                    var testGoogleId = GetStringValue(testReader, "google_user_id");
                    var testIsDeleted = GetBooleanValue(testReader, "is_deleted");
                    _logger.LogInformation("TEST: Found record - Id: {Id}, Email: {Email}, GoogleId: {GoogleId}, IsDeleted: {IsDeleted}",
                        testId, testEmail, testGoogleId, testIsDeleted);
                }
                else
                {
                    _logger.LogWarning("TEST: No records found with Email: {Email} (ignoring is_deleted)", email);
                }
            }

            // Now try the actual query with is_deleted filter
            var command = new SqlCommand(@"
                SELECT Id, UserName, Email, EmailConfirmed, PasswordHash, SecurityStamp, 
                       PhoneNumber, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, 
                       AccessFailedCount, IsActive, entry_date, last_login_at, full_name_en, 
                       full_name_ar, first_name_en, first_name_ar, last_name_en, last_name_ar,
                       google_user_id, apple_id, is_google_user, is_apple_user, is_deleted,
                       Phone, Mobile, date_of_birth, role_name
                FROM AspNetUsers 
                WHERE Email = @Email 
                  AND (is_deleted = 0 OR is_deleted IS NULL)", connection);
            command.Parameters.AddWithValue("@Email", email.Trim());

            using var reader = await command.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                var user = MapUserFromReader(reader);
                _logger.LogInformation("Found user with Email: {Email}, UserId: {UserId}, GoogleUserId: {GoogleUserId}, IsDeleted: {IsDeleted}",
                    user.Email, user.Id, user.GoogleUserId, user.IsDeleted);
                return user;
            }

            _logger.LogWarning("No active user found with Email: {Email} (after is_deleted filter)", email);

            // If no active user found, try to get ANY user (even deleted) to see what's happening
            var anyUserCommand = new SqlCommand(@"
                SELECT TOP 1 Id, Email, google_user_id, is_deleted
                FROM AspNetUsers 
                WHERE Email = @Email", connection);
            anyUserCommand.Parameters.AddWithValue("@Email", email.Trim());

            using (var anyReader = await anyUserCommand.ExecuteReaderAsync())
            {
                if (await anyReader.ReadAsync())
                {
                    var anyId = GetStringValue(anyReader, "Id");
                    var anyEmail = GetStringValue(anyReader, "Email");
                    var anyIsDeleted = GetBooleanValue(anyReader, "is_deleted");
                    _logger.LogWarning("Found deleted user - Id: {Id}, Email: {Email}, IsDeleted: {IsDeleted}. Consider updating existing user instead of creating new one.",
                        anyId, anyEmail, anyIsDeleted);
                }
            }

            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding user by email: {Email}", email);
            return null;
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

    private static string GenerateRefreshToken()
    {
        return Guid.NewGuid().ToString();
    }

    private async Task StoreRefreshTokenAsync(string userId, string refreshToken)
    {
        try
        {
            _logger.LogInformation("Attempting to store refresh token for user: {UserId}", userId);

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            // First, let's check if the refresh_token column exists
            var checkColumnCommand = new SqlCommand(@"
                SELECT COLUMN_NAME 
                FROM INFORMATION_SCHEMA.COLUMNS 
                WHERE TABLE_NAME = 'AspNetUsers' AND COLUMN_NAME IN ('refresh_token', 'refresh_token_expiry_time')", connection);

            using var reader = await checkColumnCommand.ExecuteReaderAsync();
            var columns = new List<string>();
            while (await reader.ReadAsync())
            {
                columns.Add(reader.GetString(0));
            }
            reader.Close();

            _logger.LogInformation("Available columns in AspNetUsers: {Columns}", string.Join(", ", columns));

            if (!columns.Contains("refresh_token"))
            {
                _logger.LogWarning("refresh_token column not found in AspNetUsers table. Available columns: {Columns}", string.Join(", ", columns));
                // For now, just log and continue without storing the token
                return;
            }

            // Store refresh token directly in AspNetUsers table
            var command = new SqlCommand(@"
                UPDATE AspNetUsers 
                SET refresh_token = @RefreshToken, 
                    refresh_token_expiry_time = @ExpiryTime
                WHERE Id = @UserId", connection);
            command.Parameters.AddWithValue("@UserId", userId);
            command.Parameters.AddWithValue("@RefreshToken", refreshToken);
            command.Parameters.AddWithValue("@ExpiryTime", DateTime.UtcNow.AddDays(7)); // 7 days expiry

            var rowsAffected = await command.ExecuteNonQueryAsync();
            _logger.LogInformation("Refresh token storage completed. Rows affected: {RowsAffected}", rowsAffected);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error storing refresh token for user: {UserId}. Error: {ErrorMessage}", userId, ex.Message);
            throw;
        }
    }

    private async Task<ApplicationUser?> FindUserByRefreshTokenAsync(string refreshToken)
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
                       google_user_id, apple_id, is_google_user, is_apple_user, is_deleted,
                       Phone, Mobile, date_of_birth
                FROM AspNetUsers 
                WHERE refresh_token = @RefreshToken 
                AND refresh_token_expiry_time > @CurrentTime
                AND is_deleted = 0", connection);
            command.Parameters.AddWithValue("@RefreshToken", refreshToken);
            command.Parameters.AddWithValue("@CurrentTime", DateTime.UtcNow);

            using var reader = await command.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return MapUserFromReader(reader);
            }
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding user by refresh token");
            return null;
        }
    }

    private async Task RemoveRefreshTokenAsync(string refreshToken)
    {
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            var command = new SqlCommand(@"
                UPDATE AspNetUsers 
                SET refresh_token = NULL, 
                    refresh_token_expiry_time = NULL
                WHERE refresh_token = @RefreshToken", connection);
            command.Parameters.AddWithValue("@RefreshToken", refreshToken);
            await command.ExecuteNonQueryAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing refresh token");
            // Don't throw here as this is cleanup
        }
    }

    public async Task<UserInfo> UpdateProfileAsync(string userId, UpdateProfileRequest request)
    {
        try
        {
            _logger.LogInformation("Updating profile for user: {UserId}", userId);

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            // First, get the current user
            var user = await FindUserByIdAsync(userId);
            if (user == null)
            {
                throw new UnauthorizedAccessException("User not found");
            }

            // Build the update query dynamically based on provided fields
            var updateFields = new List<string>();
            var parameters = new List<SqlParameter>();

            if (!string.IsNullOrEmpty(request.DisplayName))
            {
                updateFields.Add("UserName = @DisplayName");
                parameters.Add(new SqlParameter("@DisplayName", request.DisplayName));
            }

            if (!string.IsNullOrEmpty(request.FirstName))
            {
                updateFields.Add("FirstName = @FirstName");
                parameters.Add(new SqlParameter("@FirstName", request.FirstName));
            }

            if (!string.IsNullOrEmpty(request.LastName))
            {
                updateFields.Add("LastName = @LastName");
                parameters.Add(new SqlParameter("@LastName", request.LastName));
            }

            if (!string.IsNullOrEmpty(request.FullNameEn))
            {
                updateFields.Add("full_name_en = @FullNameEn");
                parameters.Add(new SqlParameter("@FullNameEn", request.FullNameEn));
            }

            if (!string.IsNullOrEmpty(request.FullNameAr))
            {
                updateFields.Add("full_name_ar = @FullNameAr");
                parameters.Add(new SqlParameter("@FullNameAr", request.FullNameAr));
            }

            if (!string.IsNullOrEmpty(request.FirstNameEn))
            {
                updateFields.Add("first_name_en = @FirstNameEn");
                parameters.Add(new SqlParameter("@FirstNameEn", request.FirstNameEn));
            }

            if (!string.IsNullOrEmpty(request.FirstNameAr))
            {
                updateFields.Add("first_name_ar = @FirstNameAr");
                parameters.Add(new SqlParameter("@FirstNameAr", request.FirstNameAr));
            }

            if (!string.IsNullOrEmpty(request.LastNameEn))
            {
                updateFields.Add("last_name_en = @LastNameEn");
                parameters.Add(new SqlParameter("@LastNameEn", request.LastNameEn));
            }

            if (!string.IsNullOrEmpty(request.LastNameAr))
            {
                updateFields.Add("last_name_ar = @LastNameAr");
                parameters.Add(new SqlParameter("@LastNameAr", request.LastNameAr));
            }

            if (!string.IsNullOrEmpty(request.AddressEn))
            {
                updateFields.Add("AddressEn = @AddressEn");
                parameters.Add(new SqlParameter("@AddressEn", request.AddressEn));
            }

            if (!string.IsNullOrEmpty(request.AddressAr))
            {
                updateFields.Add("AddressAr = @AddressAr");
                parameters.Add(new SqlParameter("@AddressAr", request.AddressAr));
            }

            if (!string.IsNullOrEmpty(request.City))
            {
                updateFields.Add("City = @City");
                parameters.Add(new SqlParameter("@City", request.City));
            }

            if (request.CountryId.HasValue)
            {
                updateFields.Add("CountryId = @CountryId");
                parameters.Add(new SqlParameter("@CountryId", request.CountryId.Value));
            }

            if (!string.IsNullOrEmpty(request.Phone))
            {
                updateFields.Add("Phone = @Phone");
                parameters.Add(new SqlParameter("@Phone", request.Phone));
            }

            if (!string.IsNullOrEmpty(request.Mobile))
            {
                updateFields.Add("Mobile = @Mobile");
                parameters.Add(new SqlParameter("@Mobile", request.Mobile));
            }

            if (!string.IsNullOrEmpty(request.ShippingName))
            {
                updateFields.Add("ShippingName = @ShippingName");
                parameters.Add(new SqlParameter("@ShippingName", request.ShippingName));
            }

            if (!string.IsNullOrEmpty(request.ShippingFirstname))
            {
                updateFields.Add("ShippingFirstname = @ShippingFirstname");
                parameters.Add(new SqlParameter("@ShippingFirstname", request.ShippingFirstname));
            }

            if (!string.IsNullOrEmpty(request.ShippingLastname))
            {
                updateFields.Add("ShippingLastname = @ShippingLastname");
                parameters.Add(new SqlParameter("@ShippingLastname", request.ShippingLastname));
            }

            if (!string.IsNullOrEmpty(request.ShippingAddress))
            {
                updateFields.Add("ShippingAddress = @ShippingAddress");
                parameters.Add(new SqlParameter("@ShippingAddress", request.ShippingAddress));
            }

            if (!string.IsNullOrEmpty(request.ShippingCity))
            {
                updateFields.Add("ShippingCity = @ShippingCity");
                parameters.Add(new SqlParameter("@ShippingCity", request.ShippingCity));
            }

            if (request.ShippingCountryId.HasValue)
            {
                updateFields.Add("ShippingCountryId = @ShippingCountryId");
                parameters.Add(new SqlParameter("@ShippingCountryId", request.ShippingCountryId.Value));
            }

            if (request.IsShippingAddressSame.HasValue)
            {
                updateFields.Add("IsShippingAddressSame = @IsShippingAddressSame");
                parameters.Add(new SqlParameter("@IsShippingAddressSame", request.IsShippingAddressSame.Value ? 1 : 0));
            }

            if (request.UserCurrency.HasValue)
            {
                updateFields.Add("UserCurrency = @UserCurrency");
                parameters.Add(new SqlParameter("@UserCurrency", request.UserCurrency.Value));
            }

            if (updateFields.Count == 0)
            {
                throw new ArgumentException("No fields provided for update");
            }

            // Add update timestamp
            updateFields.Add("UpdateDate = @UpdateDate");
            parameters.Add(new SqlParameter("@UpdateDate", DateTime.UtcNow));

            // Add user ID parameter
            parameters.Add(new SqlParameter("@UserId", userId));

            var updateQuery = $@"
                UPDATE AspNetUsers 
                SET {string.Join(", ", updateFields)}
                WHERE Id = @UserId";

            var command = new SqlCommand(updateQuery, connection);
            command.Parameters.AddRange(parameters.ToArray());

            var rowsAffected = await command.ExecuteNonQueryAsync();
            if (rowsAffected == 0)
            {
                throw new UnauthorizedAccessException("User not found or no changes made");
            }

            _logger.LogInformation("Successfully updated profile for user: {UserId}", userId);

            // Return updated user info
            var updatedUser = await FindUserByIdAsync(userId);
            if (updatedUser == null)
            {
                throw new UnauthorizedAccessException("Failed to retrieve updated user information");
            }

            return new UserInfo
            {
                Id = updatedUser.Id,
                Email = updatedUser.Email!,
                DisplayName = updatedUser.DisplayName ?? updatedUser.UserName!,
                CreatedAt = updatedUser.CreatedAt,
                LastLoginAt = updatedUser.LastLoginAt,
                Phone = updatedUser.Phone,
                Mobile = updatedUser.Mobile,
                DateOfBirth = updatedUser.DateOfBirth
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating profile for user: {UserId}", userId);
            throw;
        }
    }

    public async Task<bool> DeleteAccountAsync(string userId, string password)
    {
        try
        {
            _logger.LogInformation("Attempting to delete account for user: {UserId}", userId);

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            // First, verify the user exists and password is correct
            var user = await FindUserByIdAsync(userId);
            if (user == null)
            {
                throw new UnauthorizedAccessException("User not found");
            }

            // Verify password for non-Google/Apple users
            if (!(user.IsGoogleUser ?? false) && !(user.IsAppleUser ?? false))
            {
                if (string.IsNullOrEmpty(user.PasswordHash))
                {
                    throw new UnauthorizedAccessException("Password verification failed");
                }

                var passwordVerifier = new PasswordHasher<ApplicationUser>();
                var result = passwordVerifier.VerifyHashedPassword(user, user.PasswordHash, password);
                if (result == PasswordVerificationResult.Failed)
                {
                    throw new UnauthorizedAccessException("Invalid password");
                }
            }

            // Soft delete by setting is_deleted = 1
            var command = new SqlCommand(@"
                UPDATE AspNetUsers 
                SET is_deleted = 1, 
                    UpdateDate = @UpdateDate,
                    UserName = @DeletedUserName,
                    Email = @DeletedEmail
                WHERE Id = @UserId", connection);

            command.Parameters.AddWithValue("@UserId", userId);
            command.Parameters.AddWithValue("@UpdateDate", DateTime.UtcNow);
            command.Parameters.AddWithValue("@DeletedUserName", $"deleted_{userId}_{DateTime.UtcNow:yyyyMMddHHmmss}");
            command.Parameters.AddWithValue("@DeletedEmail", $"deleted_{userId}_{DateTime.UtcNow:yyyyMMddHHmmss}@deleted.local");

            var rowsAffected = await command.ExecuteNonQueryAsync();

            if (rowsAffected > 0)
            {
                _logger.LogInformation("Successfully deleted account for user: {UserId}", userId);

                // Also remove refresh token
                await RemoveRefreshTokenAsync(userId);

                return true;
            }

            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting account for user: {UserId}", userId);
            throw;
        }
    }

    public async Task<bool> ChangePasswordAsync(string userId, ChangePasswordRequest request)
    {
        try
        {
            _logger.LogInformation("Attempting to change password for user: {UserId}", userId);

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            // Get the current user
            var user = await FindUserByIdAsync(userId);
            if (user == null)
            {
                throw new UnauthorizedAccessException("User not found");
            }

            // Check if user has a password (not Google/Apple user)
            if ((user.IsGoogleUser ?? false) || (user.IsAppleUser ?? false))
            {
                throw new ArgumentException("Cannot change password for social login users");
            }

            // Verify current password
            if (string.IsNullOrEmpty(user.PasswordHash))
            {
                throw new UnauthorizedAccessException("No password set for this user");
            }

            var passwordVerifier = new PasswordHasher<ApplicationUser>();
            var result = passwordVerifier.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword);
            if (result == PasswordVerificationResult.Failed)
            {
                throw new UnauthorizedAccessException("Current password is incorrect");
            }

            // Hash new password
            var newPasswordHash = passwordVerifier.HashPassword(user, request.NewPassword);

            // Update password in database
            var command = new SqlCommand(@"
                UPDATE AspNetUsers 
                SET PasswordHash = @NewPasswordHash,
                    SecurityStamp = @SecurityStamp,
                    UpdateDate = @UpdateDate
                WHERE Id = @UserId", connection);

            command.Parameters.AddWithValue("@UserId", userId);
            command.Parameters.AddWithValue("@NewPasswordHash", newPasswordHash);
            command.Parameters.AddWithValue("@SecurityStamp", Guid.NewGuid().ToString());
            command.Parameters.AddWithValue("@UpdateDate", DateTime.UtcNow);

            var rowsAffected = await command.ExecuteNonQueryAsync();

            if (rowsAffected > 0)
            {
                _logger.LogInformation("Successfully changed password for user: {UserId}", userId);
                return true;
            }

            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error changing password for user: {UserId}", userId);
            throw;
        }
    }

    private async Task<ApplicationUser?> FindUserByIdAsync(string userId)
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
                       google_user_id, apple_id, is_google_user, is_apple_user, is_deleted,
                       Phone, Mobile, date_of_birth, role_name
                FROM AspNetUsers 
                WHERE Id = @UserId AND (is_deleted = 0 OR is_deleted IS NULL)", connection);
            command.Parameters.AddWithValue("@UserId", userId);

            using var reader = await command.ExecuteReaderAsync();
            if (await reader.ReadAsync())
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
}
