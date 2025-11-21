using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Rock_Rivals_BackEnd.Models.DTOs;
using Rock_Rivals_BackEnd.Services.Interfaces;
using Rock_Rivals_BackEnd.Extensions;
using System.Diagnostics;

namespace Rock_Rivals_BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly ILogger<AuthController> _logger;
    private readonly IApplicationLogger? _appLogger;

    public AuthController(IAuthService authService, ILogger<AuthController> logger, IApplicationLogger? appLogger = null)
    {
        _authService = authService;
        _logger = logger;
        _appLogger = appLogger;
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("AuthController", nameof(AuthController), nameof(Login), new Dictionary<string, object?> { ["email"] = request.Email }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var response = await _authService.LoginAsync(request);
            
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("AuthController", nameof(AuthController), nameof(Login), new { userId = response.User?.Id }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return Ok(response);
        }
        catch (UnauthorizedAccessException ex)
        {
            stopwatch.Stop();
            _logger.LogWarning("Login failed for email: {Email}, Reason: {Reason}", request.Email, ex.Message);
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("AuthController", $"Unauthorized in {nameof(Login)}", ex, new Dictionary<string, object?> { ["email"] = request.Email }, correlationId);
            }
            return Unauthorized(new { message = ex.Message });
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error during login for email: {Email}", request.Email);
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("AuthController", $"Exception in {nameof(Login)}", ex, new Dictionary<string, object?> { ["email"] = request.Email }, correlationId);
            }
            return StatusCode(500, new { message = "An error occurred during login" });
        }
    }

    [HttpPost("register")]
    public async Task<ActionResult<AuthResponse>> Register([FromBody] RegisterRequest request)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("AuthController", nameof(AuthController), nameof(Register), new Dictionary<string, object?> { ["email"] = request.Email }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var response = await _authService.RegisterAsync(request);
            
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("AuthController", nameof(AuthController), nameof(Register), new { userId = response.User?.Id }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return Ok(response);
        }
        catch (InvalidOperationException ex)
        {
            stopwatch.Stop();
            _logger.LogWarning("Registration failed for email: {Email}, Reason: {Reason}", request.Email, ex.Message);
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("AuthController", $"InvalidOperation in {nameof(Register)}", ex, new Dictionary<string, object?> { ["email"] = request.Email }, correlationId);
            }
            return BadRequest(new { message = ex.Message });
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error during registration for email: {Email}", request.Email);
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("AuthController", $"Exception in {nameof(Register)}", ex, new Dictionary<string, object?> { ["email"] = request.Email }, correlationId);
            }
            return StatusCode(500, new { message = "An error occurred during registration" });
        }
    }

    [HttpPost("/api/login/refreshtoken")]
    public async Task<ActionResult<AuthResponse>> RefreshToken([FromBody] RefreshTokenRequest request)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("AuthController", nameof(AuthController), nameof(RefreshToken), null, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var response = await _authService.RefreshTokenAsync(request.RefreshToken);
            
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("AuthController", nameof(AuthController), nameof(RefreshToken), new { userId = response.User?.Id }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return Ok(response);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error during token refresh");
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("AuthController", $"Exception in {nameof(RefreshToken)}", ex, null, correlationId);
            }
            return Unauthorized(new { message = "Invalid refresh token" });
        }
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<ActionResult> Logout()
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("AuthController", nameof(AuthController), nameof(Logout), null, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (userId != null)
            {
                await _authService.LogoutAsync(userId);
            }
            
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("AuthController", nameof(AuthController), nameof(Logout), new { success = true }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return Ok(new { message = "Logged out successfully" });
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error during logout");
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("AuthController", $"Exception in {nameof(Logout)}", ex, null, correlationId);
            }
            return StatusCode(500, new { message = "An error occurred during logout" });
        }
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserInfo>> GetCurrentUser()
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("AuthController", nameof(AuthController), nameof(GetCurrentUser), null, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (userId == null)
            {
                _appLogger?.LogBranchDecision("AuthController", "UserAuthenticated", "No", null, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("AuthController", nameof(AuthController), nameof(GetCurrentUser), new { error = "Unauthorized" }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return Unauthorized();
            }

            var user = await _authService.GetUserByIdAsync(userId);
            if (user == null)
            {
                _appLogger?.LogBranchDecision("AuthController", "UserFound", "NotFound", new { userId }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("AuthController", nameof(AuthController), nameof(GetCurrentUser), new { error = "NotFound" }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return NotFound();
            }

            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("AuthController", nameof(AuthController), nameof(GetCurrentUser), new { userId = user.Id }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return Ok(user);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error getting current user");
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("AuthController", $"Exception in {nameof(GetCurrentUser)}", ex, null, correlationId);
            }
            return StatusCode(500, new { message = "An error occurred while getting user information" });
        }
    }
}
