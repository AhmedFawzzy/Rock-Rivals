using Microsoft.JSInterop;
using Rock_Rivals_Client.Models;

namespace Rock_Rivals_Client.Services;

public class GoogleAuthService
{
    private readonly IJSRuntime _jsRuntime;
    private readonly HttpClient _httpClient;
    private readonly AuthService _authService;
    private readonly ILogger<GoogleAuthService> _logger;

    public GoogleAuthService(
        IJSRuntime jsRuntime, 
        HttpClient httpClient, 
        AuthService authService,
        ILogger<GoogleAuthService> logger)
    {
        _jsRuntime = jsRuntime;
        _httpClient = httpClient;
        _authService = authService;
        _logger = logger;
    }

    public async Task InitializeGoogleSignIn()
    {
        try
        {
            await _jsRuntime.InvokeVoidAsync("initializeGoogleSignIn");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initialize Google Sign-In");
        }
    }

    public async Task<string?> SignInWithGoogleAsync()
    {
        try
        {
            // Redirect to backend Google OAuth endpoint
            var backendUrl = _httpClient.BaseAddress?.ToString().TrimEnd('/');
            var googleAuthUrl = $"{backendUrl}/api/v2/login/google";
            
            // In a real implementation, you would redirect the user to this URL
            // For now, we'll return the URL for manual navigation
            return googleAuthUrl;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initiate Google Sign-In");
            return null;
        }
    }

    public async Task<bool> HandleGoogleCallbackAsync(string token)
    {
        try
        {
            if (string.IsNullOrEmpty(token))
            {
                _logger.LogWarning("No token received in Google callback");
                return false;
            }

            // Store the token and update authentication state
            await _authService.StoreTokenAsync(token);
            await _authService.LoadUserFromTokenAsync();
            
            _logger.LogInformation("Successfully handled Google OAuth callback");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to handle Google OAuth callback");
            return false;
        }
    }
}
