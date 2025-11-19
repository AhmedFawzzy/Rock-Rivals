using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Rock_Rivals_Client.Models;
using Microsoft.JSInterop;

namespace Rock_Rivals_Client.Services;

public class AuthService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<AuthService> _logger;
    private readonly ILocalStorageService _localStorage;

    public AuthService(HttpClient httpClient, ILogger<AuthService> logger, ILocalStorageService localStorage)
    {
        _httpClient = httpClient;
        _logger = logger;
        _localStorage = localStorage;
    }

    public bool IsAuthenticated { get; private set; }
    public UserInfo? CurrentUser { get; private set; }
    public string? Token { get; private set; }

    public event Action<bool>? AuthenticationStateChanged;

    public async Task InitializeAsync()
    {
        try
        {
            var token = await _localStorage.GetItemAsync<string>("authToken");
            if (!string.IsNullOrEmpty(token))
            {
                Token = token;
                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
                
                // Verify token is still valid by getting current user
                var user = await GetCurrentUserAsync();
                if (user != null)
                {
                    CurrentUser = user;
                    IsAuthenticated = true;
                    AuthenticationStateChanged?.Invoke(true);
                }
                else
                {
                    // Token is invalid, clear it
                    await LogoutAsync();
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error initializing authentication");
            await LogoutAsync();
        }
    }

    public async Task<AuthResponse?> LoginAsync(LoginRequest request)
    {
        try
        {
            var json = JsonSerializer.Serialize(request);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            
            var response = await _httpClient.PostAsync("api/auth/login", content);
            
            if (response.IsSuccessStatusCode)
            {
                var responseContent = await response.Content.ReadAsStringAsync();
                
                // Check if response is HTML (ngrok warning page) instead of JSON
                if (IsHtmlResponse(responseContent))
                {
                    _logger.LogWarning("Received HTML response instead of JSON during login - ngrok warning page detected");
                    return null;
                }
                
                var authResponse = JsonSerializer.Deserialize<AuthResponse>(responseContent, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (authResponse != null)
                {
                    await SetAuthStateAsync(authResponse);
                    return authResponse;
                }
            }
            else
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                _logger.LogWarning("Login failed: {Error}", errorContent);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during login");
        }

        return null;
    }

    public async Task<AuthResponse?> RegisterAsync(RegisterRequest request)
    {
        try
        {
            var json = JsonSerializer.Serialize(request);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            
            var response = await _httpClient.PostAsync("api/auth/register", content);
            
            if (response.IsSuccessStatusCode)
            {
                var responseContent = await response.Content.ReadAsStringAsync();
                
                // Check if response is HTML (ngrok warning page) instead of JSON
                if (IsHtmlResponse(responseContent))
                {
                    _logger.LogWarning("Received HTML response instead of JSON during login - ngrok warning page detected");
                    return null;
                }
                
                var authResponse = JsonSerializer.Deserialize<AuthResponse>(responseContent, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (authResponse != null)
                {
                    await SetAuthStateAsync(authResponse);
                    return authResponse;
                }
            }
            else
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                _logger.LogWarning("Registration failed: {Error}", errorContent);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during registration");
        }

        return null;
    }

    public async Task LogoutAsync()
    {
        try
        {
            if (IsAuthenticated)
            {
                await _httpClient.PostAsync("api/auth/logout", null);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during logout");
        }
        finally
        {
            await ClearAuthStateAsync();
        }
    }

    public async Task<AuthResponse?> GoogleTokenLoginAsync(string idToken)
    {
        try
        {
            var request = new { IdToken = idToken };
            var json = JsonSerializer.Serialize(request);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            
            var response = await _httpClient.PostAsync("api/v2/login/google-token-login", content);
            
            if (response.IsSuccessStatusCode)
            {
                var responseContent = await response.Content.ReadAsStringAsync();
                _logger.LogInformation("Google login response: {Content}", responseContent);
                
                // Check if response is HTML (ngrok warning page) instead of JSON
                if (IsHtmlResponse(responseContent))
                {
                    _logger.LogWarning("Received HTML response instead of JSON during Google login - ngrok warning page detected");
                    return null;
                }
                
                // Parse the response manually since it doesn't match AuthResponse structure
                using var document = JsonDocument.Parse(responseContent);
                var root = document.RootElement;
                
                var authResponse = new AuthResponse
                {
                    Token = root.GetProperty("access_token").GetString() ?? "",
                    RefreshToken = "", // Not provided in this endpoint
                    ExpiresAt = DateTime.UtcNow.AddSeconds(3600), // 1 hour from now
                    User = new UserInfo
                    {
                        Id = root.GetProperty("user").GetProperty("id").GetString() ?? "",
                        Email = root.GetProperty("user").GetProperty("email").GetString() ?? "",
                        DisplayName = root.GetProperty("user").GetProperty("displayName").GetString() ?? "",
                        CreatedAt = DateTime.UtcNow, // Not provided in response
                        LastLoginAt = DateTime.UtcNow
                    }
                };
                
                await SetAuthStateAsync(authResponse);
                return authResponse;
            }
            else
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                _logger.LogWarning("Google login failed: {StatusCode} - {Error}", response.StatusCode, errorContent);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during Google login");
        }

        return null;
    }

    // Helper method to check if response content is HTML (ngrok warning page)
    private bool IsHtmlResponse(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return false;
            
        var trimmed = content.TrimStart();
        return trimmed.StartsWith("<!DOCTYPE", StringComparison.OrdinalIgnoreCase) ||
               trimmed.StartsWith("<html", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<UserInfo?> GetCurrentUserAsync()
    {
        try
        {
            var response = await _httpClient.GetAsync("api/auth/me");
            
            if (response.IsSuccessStatusCode)
            {
                var responseContent = await response.Content.ReadAsStringAsync();
                
                // Check if response is HTML (ngrok warning page) instead of JSON
                if (IsHtmlResponse(responseContent))
                {
                    _logger.LogWarning("Received HTML response instead of JSON - ngrok warning page detected");
                    return null;
                }
                
                var user = JsonSerializer.Deserialize<UserInfo>(responseContent, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
                return user;
            }
        }
        catch (JsonException jsonEx)
        {
            _logger.LogError(jsonEx, "Error deserializing user info - response may be HTML instead of JSON");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting current user");
        }

        return null;
    }

    public async Task StoreTokenAsync(string token)
    {
        try
        {
            Token = token;
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            await _localStorage.SetItemAsync("authToken", token);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error storing token");
        }
    }

    public async Task LoadUserFromTokenAsync()
    {
        try
        {
            if (!string.IsNullOrEmpty(Token))
            {
                var user = await GetCurrentUserAsync();
                if (user != null)
                {
                    CurrentUser = user;
                    IsAuthenticated = true;
                    AuthenticationStateChanged?.Invoke(true);
                }
                else
                {
                    // Token is invalid, clear it
                    await LogoutAsync();
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading user from token");
            await LogoutAsync();
        }
    }

    private async Task SetAuthStateAsync(AuthResponse authResponse)
    {
        Token = authResponse.Token;
        CurrentUser = authResponse.User;
        IsAuthenticated = true;

        await _localStorage.SetItemAsync("authToken", authResponse.Token);
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authResponse.Token);
        
        AuthenticationStateChanged?.Invoke(true);
    }

    private async Task ClearAuthStateAsync()
    {
        Token = null;
        CurrentUser = null;
        IsAuthenticated = false;

        await _localStorage.RemoveItemAsync("authToken");
        _httpClient.DefaultRequestHeaders.Authorization = null;
        
        AuthenticationStateChanged?.Invoke(false);
    }
}

// Local storage service interface
public interface ILocalStorageService
{
    Task<T?> GetItemAsync<T>(string key);
    Task SetItemAsync<T>(string key, T value);
    Task RemoveItemAsync(string key);
}

// Local storage service implementation
public class LocalStorageService : ILocalStorageService
{
    private readonly IJSRuntime _jsRuntime;

    public LocalStorageService(IJSRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    public async Task<T?> GetItemAsync<T>(string key)
    {
        try
        {
            var json = await _jsRuntime.InvokeAsync<string>("localStorage.getItem", key);
            return json != null ? JsonSerializer.Deserialize<T>(json) : default;
        }
        catch
        {
            return default;
        }
    }

    public async Task SetItemAsync<T>(string key, T value)
    {
        try
        {
            var json = JsonSerializer.Serialize(value);
            await _jsRuntime.InvokeVoidAsync("localStorage.setItem", key, json);
        }
        catch
        {
            // Ignore errors
        }
    }

    public async Task RemoveItemAsync(string key)
    {
        try
        {
            await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", key);
        }
        catch
        {
            // Ignore errors
        }
    }
}

