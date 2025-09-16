//using Microsoft.AspNetCore.Authentication;
//using Microsoft.AspNetCore.Authentication.Google;
//using Microsoft.AspNetCore.Authorization;
//using Microsoft.AspNetCore.Identity;
//using Microsoft.AspNetCore.Mvc;
//using Rock_Rivals_BackEnd.Models.Identity;
//using Rock_Rivals_BackEnd.Services;
//using Rock_Rivals_BackEnd.Services.Interfaces;
//using System.Security.Claims;

//namespace Rock_Rivals_BackEnd.Controllers;

//[ApiController]
//[Route("api/v2/login")]
//public class GoogleAuthController : ControllerBase
//{
//    private readonly UserManager<ApplicationUser> _userManager;
//    private readonly SignInManager<ApplicationUser> _signInManager;
//    private readonly IAuthService _authService;
//    private readonly ILogger<GoogleAuthController> _logger;

//    public GoogleAuthController(
//        UserManager<ApplicationUser> userManager,
//        SignInManager<ApplicationUser> signInManager,
//        IAuthService authService,
//        ILogger<GoogleAuthController> logger)
//    {
//        _userManager = userManager;
//        _signInManager = signInManager;
//        _authService = authService;
//        _logger = logger;
//    }

//    [HttpGet("google")]
//    public IActionResult GoogleLogin()
//    {
//        var properties = new AuthenticationProperties
//        {
//            RedirectUri = Url.Action("GoogleCallback")
//        };
        
//        return Challenge(properties, GoogleDefaults.AuthenticationScheme);
//    }

//    [HttpGet("google-callback")]
//    public async Task<IActionResult> GoogleCallback()
//    {
//        try
//        {
//            var result = await HttpContext.AuthenticateAsync(GoogleDefaults.AuthenticationScheme);
            
//            if (!result.Succeeded)
//            {
//                _logger.LogWarning("Google authentication failed");
//                return Redirect($"{Request.Scheme}://{Request.Host}/login?error=google_auth_failed");
//            }

//            var claims = result.Principal?.Claims.ToList();
//            if (claims == null || !claims.Any())
//            {
//                _logger.LogWarning("No claims received from Google");
//                return Redirect($"{Request.Scheme}://{Request.Host}/login?error=no_claims");
//            }

//            // Extract Google user information
//            var email = claims.FirstOrDefault(x => x.Type == ClaimTypes.Email)?.Value;
//            var name = claims.FirstOrDefault(x => x.Type == ClaimTypes.Name)?.Value;
//            var givenName = claims.FirstOrDefault(x => x.Type == ClaimTypes.GivenName)?.Value;
//            var surname = claims.FirstOrDefault(x => x.Type == ClaimTypes.Surname)?.Value;
//            var googleId = claims.FirstOrDefault(x => x.Type == ClaimTypes.NameIdentifier)?.Value;

//            if (string.IsNullOrEmpty(email))
//            {
//                _logger.LogWarning("No email received from Google");
//                return Redirect($"{Request.Scheme}://{Request.Host}/login?error=no_email");
//            }

//            // Check if user exists
//            var user = await _userManager.FindByEmailAsync(email);
            
//            if (user == null)
//            {
//                // Create new user
//                user = new ApplicationUser
//                {
//                    UserName = email,
//                    Email = email,
//                    EmailConfirmed = true,
//                    DisplayName = name ?? $"{givenName} {surname}".Trim(),
//                    FullNameEn = name ?? $"{givenName} {surname}".Trim(),
//                    FirstName = givenName ?? "",
//                    LastName = surname ?? "",
//                    CreatedAt = DateTime.UtcNow,
//                    LastLoginAt = DateTime.UtcNow,
//                    IsActive = true
//                };

//                var createResult = await _userManager.CreateAsync(user);
//                if (!createResult.Succeeded)
//                {
//                    _logger.LogError("Failed to create user: {Errors}", string.Join(", ", createResult.Errors.Select(e => e.Description)));
//                    return Redirect($"{Request.Scheme}://{Request.Host}/login?error=user_creation_failed");
//                }

//                _logger.LogInformation("Created new user via Google OAuth: {Email}", email);
//            }
//            else
//            {
//                // Update last login
//                user.LastLoginAt = DateTime.UtcNow;
//                await _userManager.UpdateAsync(user);
//                _logger.LogInformation("User logged in via Google OAuth: {Email}", email);
//            }

//            // Generate JWT token
//            var token = await _authService.GenerateJwtTokenAsync(user);
            
//            if (string.IsNullOrEmpty(token))
//            {
//                _logger.LogError("Failed to generate JWT token for user: {Email}", email);
//                return Redirect($"{Request.Scheme}://{Request.Host}/login?error=token_generation_failed");
//            }

//            // Redirect to frontend with token
//            var frontendUrl = $"{Request.Scheme}://{Request.Host}";
//            var redirectUrl = $"{frontendUrl}/auth-callback?token={Uri.EscapeDataString(token)}&provider=google";
            
//            return Redirect(redirectUrl);
//        }
//        catch (Exception ex)
//        {
//            _logger.LogError(ex, "Error in Google OAuth callback");
//            return Redirect($"{Request.Scheme}://{Request.Host}/login?error=oauth_callback_error");
//        }
//    }

//    [HttpGet("google-info")]
//    [Authorize]
//    public async Task<IActionResult> GetGoogleUserInfo()
//    {
//        try
//        {
//            var user = await _userManager.GetUserAsync(User);
//            if (user == null)
//            {
//                return Unauthorized();
//            }

//            return Ok(new
//            {
//                Id = user.Id,
//                Email = user.Email,
//                DisplayName = user.DisplayName,
//                FirstName = user.FirstName,
//                LastName = user.LastName,
//                Provider = "Google"
//            });
//        }
//        catch (Exception ex)
//        {
//            _logger.LogError(ex, "Error getting Google user info");
//            return StatusCode(500, "Internal server error");
//        }
//    }
//}
