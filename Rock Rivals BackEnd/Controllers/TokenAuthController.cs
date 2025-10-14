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

    [HttpPost("google-token-login")]
    public async Task<IActionResult> GoogleTokenLogin([FromBody] GoogleTokenRequest request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.IdToken))
            {
                return BadRequest(new { message = "Google ID token is required." });
            }

            var response = await _authService.GoogleTokenLoginAsync(request.IdToken);
            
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
            return BadRequest(new { message = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning("Google authentication failed: {Error}", ex.Message);
            return Unauthorized(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError("Google authentication error: {Error}", ex.Message);
            return BadRequest(new { message = ex.Message });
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
