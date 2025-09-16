using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Rock_Rivals_BackEnd.Models.Identity;
using Rock_Rivals_BackEnd.Services.Interfaces;
using Google.Apis.Auth;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

namespace Rock_Rivals_BackEnd.Controllers;

[ApiController]
[Route("api/v2/login")]
public class TokenAuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IAuthService _authService;
    private readonly ILogger<TokenAuthController> _logger;

    public TokenAuthController(
        UserManager<ApplicationUser> userManager,
        IAuthService authService,
        ILogger<TokenAuthController> logger)
    {
        _userManager = userManager;
        _authService = authService;
        _logger = logger;
    }

    [HttpPost("google-token-login")]
    public async Task<IActionResult> GoogleTokenLogin([FromBody] GoogleTokenRequest request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.IdToken))
            {
                return BadRequest(new { message = "Google ID token is required." });
            }

            // Validate Google ID token
            GoogleJsonWebSignature.Payload validPayload;
            try
            {
                validPayload = await GoogleJsonWebSignature.ValidateAsync(request.IdToken);
            }
            catch (InvalidJwtException ex)
            {
                _logger.LogWarning("Invalid Google ID token: {Error}", ex.Message);
                return BadRequest(new { message = "Invalid Google ID token." });
            }

            // Check if user exists by Google ID
            var user = await _userManager.Users
                .FirstOrDefaultAsync(u => u.GoogleUserId == validPayload.Subject && !u.IsDeleted);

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
                    return BadRequest(new { message = $"User creation failed: {errors}" });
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

                if (string.IsNullOrEmpty(user.DisplayName) && !string.IsNullOrEmpty(validPayload.Name))
                {
                    user.DisplayName = validPayload.Name;
                    user.FullNameEn = validPayload.Name;
                    user.FullNameAr = validPayload.Name;
                    user.ShippingName = validPayload.Name;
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

                if (updated)
                {
                    var updateResult = await _userManager.UpdateAsync(user);
                    if (!updateResult.Succeeded)
                    {
                        var errors = string.Join(", ", updateResult.Errors.Select(e => e.Description));
                        _logger.LogError("User update failed: {Errors}", errors);
                        return BadRequest(new { message = $"User update failed: {errors}" });
                    }
                }
            }

            // Check if user is approved/active
            if (!user.IsApproved || !user.IsActive)
            {
                return BadRequest(new { message = "Account is not approved or active." });
            }

            // Generate JWT token
            var token = await _authService.GenerateJwtTokenAsync(user);

            // Update last login
            user.LastLoginAt = DateTime.UtcNow;
            await _userManager.UpdateAsync(user);

            return Ok(new
            {
                access_token = token,
                token_type = "bearer",
                expires_in = 3600, // 1 hour
                user = new
                {
                    id = user.Id,
                    userName = user.UserName,
                    email = user.Email,
                    displayName = user.DisplayName,
                    firstName = user.FirstName,
                    lastName = user.LastName,
                    googleUserId = user.GoogleUserId,
                    isGoogleUser = user.IsGoogleUser
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in Google token login");
            return StatusCode(500, new { message = "An error occurred during authentication." });
        }
    }

    [HttpPost("apple-token-login")]
    public async Task<IActionResult> AppleTokenLogin([FromBody] AppleTokenRequest request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.IdToken))
            {
                return BadRequest(new { message = "Apple ID token is required." });
            }

            // Parse and validate Apple ID token
            var handler = new JwtSecurityTokenHandler();
            var jsonToken = handler.ReadToken(request.IdToken) as JwtSecurityToken;

            if (jsonToken == null)
            {
                return BadRequest(new { message = "Invalid Apple ID token format." });
            }

            var appleUserId = jsonToken.Claims.FirstOrDefault(c => c.Type == "sub")?.Value;
            var email = jsonToken.Claims.FirstOrDefault(c => c.Type == "email")?.Value;
            var emailVerified = jsonToken.Claims.FirstOrDefault(c => c.Type == "email_verified")?.Value == "true";

            if (string.IsNullOrEmpty(appleUserId))
            {
                return BadRequest(new { message = "Could not retrieve Apple user ID from token." });
            }

            ApplicationUser? user = null;

            // First try to find by Apple ID
            user = await _userManager.Users
                .FirstOrDefaultAsync(u => u.AppleId == appleUserId && !u.IsDeleted);

            // If not found and email is available, try to find by email
            if (user == null && !string.IsNullOrEmpty(email))
            {
                user = await _userManager.FindByEmailAsync(email);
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
                    return BadRequest(new { message = $"Apple user creation failed: {errors}" });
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
                        return BadRequest(new { message = $"User update failed: {errors}" });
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
                return BadRequest(new { message = "Account is not approved or active." });
            }

            // Generate JWT token
            var token = await _authService.GenerateJwtTokenAsync(user);

            // Update last login
            user.LastLoginAt = DateTime.UtcNow;
            await _userManager.UpdateAsync(user);

            return Ok(new
            {
                access_token = token,
                token_type = "bearer",
                expires_in = 3600, // 1 hour
                user = new
                {
                    id = user.Id,
                    userName = user.UserName,
                    email = user.Email,
                    displayName = user.DisplayName,
                    firstName = user.FirstName,
                    lastName = user.LastName,
                    appleUserId = user.AppleId,
                    isAppleUser = user.IsAppleUser
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in Apple token login");
            return StatusCode(500, new { message = "An error occurred during authentication." });
        }
    }
}

public class GoogleTokenRequest
{
    public string IdToken { get; set; } = string.Empty;
}

public class AppleTokenRequest
{
    public string IdToken { get; set; } = string.Empty;
}
