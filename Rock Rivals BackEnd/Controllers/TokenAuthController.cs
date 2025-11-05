using Microsoft.AspNetCore.Mvc;
using Rock_Rivals_BackEnd.Services.Interfaces;

namespace Rock_Rivals_BackEnd.Controllers;

[ApiController]
[Route("api/v2/login")]
public class TokenAuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly ILogger<TokenAuthController> _logger;

    public TokenAuthController(
        IAuthService authService,
        ILogger<TokenAuthController> logger)
    {
        _authService = authService;
        _logger = logger;
    }

    [HttpGet("health")]
    public IActionResult HealthCheck()
    {
        try
        {
            return Ok(new
            {
                status = "healthy",
                timestamp = DateTime.UtcNow,
                environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Unknown",
                googleAuthAvailable = true,
                version = "1.0.0"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Health check failed");
            return StatusCode(500, new { status = "unhealthy", error = ex.Message });
        }
    }

    [HttpPost("google-token-login")]
    public async Task<IActionResult> GoogleTokenLogin([FromBody] GoogleTokenRequest request)
    {
        try
        {
            _logger.LogInformation("Google token login attempt started");
            
            if (string.IsNullOrWhiteSpace(request.IdToken))
            {
                _logger.LogWarning("Google token login failed: ID token is null or empty");
                return BadRequest(new { message = "Google ID token is required." });
            }

            _logger.LogInformation("Calling AuthService.GoogleTokenLoginAsync");
            var response = await _authService.GoogleTokenLoginAsync(request.IdToken);
            
            _logger.LogInformation("Google token login successful for user: {Email}", response.User.Email);
            
            return Ok(new
            {
                access_token = response.Token,
                refresh_token = response.RefreshToken,
                token_type = "bearer",
                expires_in = 3600, // 1 hour
                user = new
                {
                    id = response.User.Id,
                    userName = response.User.Email,
                    email = response.User.Email,
                    displayName = response.User.DisplayName,
                    firstName = response.User.DisplayName?.Split(' ').FirstOrDefault(),
                    lastName = response.User.DisplayName?.Split(' ').Skip(1).FirstOrDefault(),
                    googleUserId = response.User.Id, // This would need to be added to UserInfo if needed
                    isGoogleUser = true
                }
            });
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning("Invalid Google token request: {Error}", ex.Message);
            return BadRequest(new { message = ex.Message, errorType = "ArgumentException" });
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning("Google authentication failed: {Error}", ex.Message);
            return Unauthorized(new { message = ex.Message, errorType = "UnauthorizedAccessException" });
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError("Google authentication error: {Error}", ex.Message);
            return BadRequest(new { message = ex.Message, errorType = "InvalidOperationException" });
        }
        catch (System.Net.Http.HttpRequestException ex)
        {
            _logger.LogError(ex, "Network error during Google token validation: {Message}", ex.Message);
            return StatusCode(503, new { message = "Unable to validate Google token due to network issues.", errorType = "NetworkError" });
        }
        catch (Google.Apis.Auth.InvalidJwtException ex)
        {
            _logger.LogWarning("Invalid Google JWT token: {Error}", ex.Message);
            return BadRequest(new { message = "Invalid Google ID token.", errorType = "InvalidJwtException" });
        }
        catch (System.Data.SqlClient.SqlException ex)
        {
            _logger.LogError(ex, "Database error during Google authentication: {Message}", ex.Message);
            return StatusCode(500, new { message = "Database error occurred during authentication.", errorType = "DatabaseError" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error in Google token login - Type: {ExceptionType}, Message: {Message}, StackTrace: {StackTrace}", 
                ex.GetType().Name, ex.Message, ex.StackTrace);
            
            // Return more detailed error information for debugging (remove in production if needed)
            return StatusCode(500, new { 
                message = "An error occurred during authentication.", 
                errorType = ex.GetType().Name,
                details = ex.Message // Remove this line in production for security
            });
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

            var response = await _authService.AppleTokenLoginAsync(request.IdToken);
            
            return Ok(new
            {
                access_token = response.Token,
                refresh_token = response.RefreshToken,
                token_type = "bearer",
                expires_in = 3600, // 1 hour
                user = new
                {
                    id = response.User.Id,
                    userName = response.User.Email,
                    email = response.User.Email,
                    displayName = response.User.DisplayName,
                    firstName = response.User.DisplayName?.Split(' ').FirstOrDefault(),
                    lastName = response.User.DisplayName?.Split(' ').Skip(1).FirstOrDefault(),
                    appleUserId = response.User.Id, // This would need to be added to UserInfo if needed
                    isAppleUser = true
                }
            });
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning("Invalid Apple token request: {Error}", ex.Message);
            return BadRequest(new { message = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning("Apple authentication failed: {Error}", ex.Message);
            return Unauthorized(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError("Apple authentication error: {Error}", ex.Message);
            return BadRequest(new { message = ex.Message });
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
