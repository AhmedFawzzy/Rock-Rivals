# Google Authentication Guide for Blazor WebAssembly and ASP.NET Core API

This guide provides detailed steps to implement Google login for a Blazor WebAssembly frontend with an ASP.NET Core API backend using OAuth 2.0.

---

## Prerequisites

### Google Cloud Console Setup

1. Go to [Google Cloud Console](https://console.cloud.google.com/)
2. Create a new project or select an existing one
3. Enable the Google+ API
4. Navigate to **Credentials** → **Create Credentials** → **OAuth 2.0 Client ID**
5. Set application type to **Web application**
6. Add authorized redirect URIs:
   - `https://localhost:7xxx/signin-google` (your API URL)
   - `https://localhost:5xxx/authentication/login-callback` (your Blazor app URL)
7. Save the **Client ID** and **Client Secret**

---

## Part 1: ASP.NET Core API Setup

### Step 1.1: Install Required NuGet Packages

```bash
dotnet add package Microsoft.AspNetCore.Authentication.JwtBearer
dotnet add package Microsoft.AspNetCore.Authentication.Google
dotnet add package System.IdentityModel.Tokens.Jwt
```

### Step 1.2: Configure appsettings.json

```json
{
  "GoogleAuth": {
    "ClientId": "YOUR_GOOGLE_CLIENT_ID",
    "ClientSecret": "YOUR_GOOGLE_CLIENT_SECRET"
  },
  "JwtSettings": {
    "Secret": "YOUR_SECRET_KEY_AT_LEAST_32_CHARACTERS",
    "Issuer": "https://localhost:7xxx",
    "Audience": "https://localhost:5xxx",
    "ExpiryMinutes": 60
  }
}
```

### Step 1.3: Create JWT Configuration Model

Create a new file `JwtSettings.cs`:

```csharp
public class JwtSettings
{
    public string Secret { get; set; }
    public string Issuer { get; set; }
    public string Audience { get; set; }
    public int ExpiryMinutes { get; set; }
}
```

### Step 1.4: Configure Services in Program.cs

```csharp
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.IdentityModel.Tokens;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Add services
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Configure JWT Settings
var jwtSettings = builder.Configuration.GetSection("JwtSettings").Get<JwtSettings>();
builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("JwtSettings"));

// Configure CORS for Blazor WebAssembly
builder.Services.AddCors(options =>
{
    options.AddPolicy("BlazorWasmPolicy", policy =>
    {
        policy.WithOrigins("https://localhost:5xxx") // Your Blazor app URL
              .AllowAnyMethod()
              .AllowAnyHeader()
              .AllowCredentials();
    });
});

// Configure Authentication
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtSettings.Issuer,
        ValidAudience = jwtSettings.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(jwtSettings.Secret))
    };
})
.AddGoogle(options =>
{
    options.ClientId = builder.Configuration["GoogleAuth:ClientId"];
    options.ClientSecret = builder.Configuration["GoogleAuth:ClientSecret"];
    options.SaveTokens = true;
});

builder.Services.AddAuthorization();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors("BlazorWasmPolicy");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
```

### Step 1.5: Create Authentication Controller

Create a new file `Controllers/AuthController.cs`:

```csharp
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly JwtSettings _jwtSettings;

    public AuthController(IOptions<JwtSettings> jwtSettings)
    {
        _jwtSettings = jwtSettings.Value;
    }

    [HttpGet("google-login")]
    public IActionResult GoogleLogin(string returnUrl = "/")
    {
        var properties = new AuthenticationProperties
        {
            RedirectUri = Url.Action(nameof(GoogleCallback), new { returnUrl })
        };
        return Challenge(properties, GoogleDefaults.AuthenticationScheme);
    }

    [HttpGet("google-callback")]
    public async Task<IActionResult> GoogleCallback(string returnUrl = "/")
    {
        var authenticateResult = await HttpContext.AuthenticateAsync(GoogleDefaults.AuthenticationScheme);

        if (!authenticateResult.Succeeded)
            return BadRequest("Google authentication failed");

        var claims = authenticateResult.Principal.Claims;
        var email = claims.FirstOrDefault(c => c.Type == ClaimTypes.Email)?.Value;
        var name = claims.FirstOrDefault(c => c.Type == ClaimTypes.Name)?.Value;
        var nameIdentifier = claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier)?.Value;

        // Generate JWT token
        var token = GenerateJwtToken(email, name, nameIdentifier);

        // Redirect back to Blazor app with token
        var clientUrl = $"{_jwtSettings.Audience}/authentication/login-callback?token={token}";
        return Redirect(clientUrl);
    }

    [HttpPost("google-token")]
    public async Task<IActionResult> GoogleToken([FromBody] GoogleTokenRequest request)
    {
        // Verify Google token and create JWT
        // This endpoint is for client-side flow
        try
        {
            var payload = await ValidateGoogleToken(request.IdToken);
            
            if (payload == null)
                return Unauthorized("Invalid Google token");

            var token = GenerateJwtToken(payload.Email, payload.Name, payload.Subject);
            
            return Ok(new { token, email = payload.Email, name = payload.Name });
        }
        catch (Exception ex)
        {
            return BadRequest($"Token validation failed: {ex.Message}");
        }
    }

    private string GenerateJwtToken(string email, string name, string userId)
    {
        var tokenHandler = new JwtSecurityTokenHandler();
        var key = Encoding.UTF8.GetBytes(_jwtSettings.Secret);

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.Email, email),
                new Claim(ClaimTypes.Name, name),
                new Claim(ClaimTypes.NameIdentifier, userId),
                new Claim(JwtRegisteredClaimNames.Sub, userId),
                new Claim(JwtRegisteredClaimNames.Email, email),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            }),
            Expires = DateTime.UtcNow.AddMinutes(_jwtSettings.ExpiryMinutes),
            Issuer = _jwtSettings.Issuer,
            Audience = _jwtSettings.Audience,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(key),
                SecurityAlgorithms.HmacSha256Signature)
        };

        var token = tokenHandler.CreateToken(tokenDescriptor);
        return tokenHandler.WriteToken(token);
    }

    private async Task<GoogleJsonWebSignature.Payload> ValidateGoogleToken(string idToken)
    {
        var settings = new GoogleJsonWebSignature.ValidationSettings
        {
            Audience = new[] { _jwtSettings.Audience }
        };

        return await GoogleJsonWebSignature.ValidateAsync(idToken, settings);
    }
}

public class GoogleTokenRequest
{
    public string IdToken { get; set; }
}
```

---

## Part 2: Blazor WebAssembly Setup

### Step 2.1: Install NuGet Packages

```bash
dotnet add package Microsoft.AspNetCore.Components.WebAssembly.Authentication
dotnet add package Microsoft.Extensions.Http
```

### Step 2.2: Configure Program.cs

Update your Blazor WASM `Program.cs`:

```csharp
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.AspNetCore.Components.Authorization;
using BlazorWasmApp;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// Configure HttpClient for API calls
builder.Services.AddScoped(sp => new HttpClient 
{ 
    BaseAddress = new Uri("https://localhost:7xxx") // Your API URL
});

// Add authentication services
builder.Services.AddAuthorizationCore();
builder.Services.AddScoped<AuthenticationStateProvider, CustomAuthStateProvider>();
builder.Services.AddScoped<IAuthService, AuthService>();

await builder.Build().RunAsync();
```

### Step 2.3: Create Authentication Service

Create a new file `Services/AuthService.cs`:

```csharp
using System.Net.Http.Json;
using Microsoft.JSInterop;

public interface IAuthService
{
    Task<string> GetGoogleLoginUrl();
    Task<bool> LoginWithGoogle(string token);
    Task Logout();
    Task<string> GetToken();
}

public class AuthService : IAuthService
{
    private const string TOKEN_KEY = "authToken";
    private readonly HttpClient _httpClient;
    private readonly IJSRuntime _jsRuntime;

    public AuthService(HttpClient httpClient, IJSRuntime jsRuntime)
    {
        _httpClient = httpClient;
        _jsRuntime = jsRuntime;
    }

    public async Task<string> GetGoogleLoginUrl()
    {
        return $"{_httpClient.BaseAddress}api/auth/google-login";
    }

    public async Task<bool> LoginWithGoogle(string token)
    {
        await SetToken(token);
        return true;
    }

    public async Task Logout()
    {
        await RemoveToken();
    }

    public async Task<string> GetToken()
    {
        try
        {
            return await _jsRuntime.InvokeAsync<string>("localStorage.getItem", TOKEN_KEY);
        }
        catch
        {
            return null;
        }
    }

    private async Task SetToken(string token)
    {
        await _jsRuntime.InvokeVoidAsync("localStorage.setItem", TOKEN_KEY, token);
    }

    private async Task RemoveToken()
    {
        await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", TOKEN_KEY);
    }
}
```

### Step 2.4: Create Custom Authentication State Provider

Create a new file `Services/CustomAuthStateProvider.cs`:

```csharp
using Microsoft.AspNetCore.Components.Authorization;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;

public class CustomAuthStateProvider : AuthenticationStateProvider
{
    private readonly IAuthService _authService;
    private readonly HttpClient _httpClient;

    public CustomAuthStateProvider(IAuthService authService, HttpClient httpClient)
    {
        _authService = authService;
        _httpClient = httpClient;
    }

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var token = await _authService.GetToken();

        if (string.IsNullOrEmpty(token))
            return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));

        var claims = ParseClaimsFromJwt(token);
        var identity = new ClaimsIdentity(claims, "jwt");
        var user = new ClaimsPrincipal(identity);

        // Set authorization header
        _httpClient.DefaultRequestHeaders.Authorization = 
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        return new AuthenticationState(user);
    }

    public void NotifyAuthenticationStateChanged()
    {
        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
    }

    private IEnumerable<Claim> ParseClaimsFromJwt(string jwt)
    {
        var handler = new JwtSecurityTokenHandler();
        var token = handler.ReadJwtToken(jwt);
        return token.Claims;
    }
}
```

### Step 2.5: Create Login Page

Create a new file `Pages/Login.razor`:

```razor
@page "/login"
@inject IAuthService AuthService
@inject NavigationManager Navigation

<div class="container mt-5">
    <div class="row justify-content-center">
        <div class="col-md-6">
            <div class="card">
                <div class="card-body text-center">
                    <h3 class="card-title mb-4">Login</h3>
                    <button class="btn btn-primary btn-lg" @onclick="LoginWithGoogle">
                        <i class="fab fa-google me-2"></i> Sign in with Google
                    </button>
                </div>
            </div>
        </div>
    </div>
</div>

@code {
    private async Task LoginWithGoogle()
    {
        var loginUrl = await AuthService.GetGoogleLoginUrl();
        Navigation.NavigateTo(loginUrl, forceLoad: true);
    }
}
```

### Step 2.6: Create Login Callback Page

Create a new file `Pages/LoginCallback.razor`:

```razor
@page "/authentication/login-callback"
@inject IAuthService AuthService
@inject NavigationManager Navigation
@inject AuthenticationStateProvider AuthStateProvider

<div class="container mt-5 text-center">
    <h3>Processing login...</h3>
    <div class="spinner-border text-primary" role="status">
        <span class="visually-hidden">Loading...</span>
    </div>
</div>

@code {
    protected override async Task OnInitializedAsync()
    {
        var uri = new Uri(Navigation.Uri);
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(uri.Query);
        
        var token = query.TryGetValue("token", out var tokenValue) ? tokenValue.ToString() : null;

        if (!string.IsNullOrEmpty(token))
        {
            await AuthService.LoginWithGoogle(token);
            
            if (AuthStateProvider is CustomAuthStateProvider customProvider)
            {
                customProvider.NotifyAuthenticationStateChanged();
            }

            Navigation.NavigateTo("/");
        }
        else
        {
            Navigation.NavigateTo("/login");
        }
    }
}
```

### Step 2.7: Update App.razor

Update your `App.razor` file:

```razor
<CascadingAuthenticationState>
    <Router AppAssembly="@typeof(App).Assembly">
        <Found Context="routeData">
            <AuthorizeRouteView RouteData="@routeData" DefaultLayout="@typeof(MainLayout)">
                <NotAuthorized>
                    @if (context.User.Identity?.IsAuthenticated != true)
                    {
                        <RedirectToLogin />
                    }
                    else
                    {
                        <p role="alert">You are not authorized to access this resource.</p>
                    }
                </NotAuthorized>
            </AuthorizeRouteView>
        </Found>
        <NotFound>
            <PageTitle>Not found</PageTitle>
            <LayoutView Layout="@typeof(MainLayout)">
                <p role="alert">Sorry, there's nothing at this address.</p>
            </LayoutView>
        </NotFound>
    </Router>
</CascadingAuthenticationState>
```

### Step 2.8: Create RedirectToLogin Component

Create a new file `Shared/RedirectToLogin.razor`:

```razor
@inject NavigationManager Navigation

@code {
    protected override void OnInitialized()
    {
        Navigation.NavigateTo("/login");
    }
}
```

### Step 2.9: Add Authorization to Pages (Example)

For any page that requires authentication, add the `@attribute [Authorize]` directive:

```razor
@page "/protected"
@attribute [Authorize]
@using Microsoft.AspNetCore.Authorization

<h3>Protected Page</h3>

<AuthorizeView>
    <Authorized>
        <p>Hello, @context.User.Identity.Name!</p>
        <p>Email: @context.User.FindFirst("email")?.Value</p>
    </Authorized>
</AuthorizeView>
```

---

## Part 3: Testing

### Step 3.1: Update Launch URLs

Make sure your `launchSettings.json` files have the correct URLs:

**API launchSettings.json:**
```json
"https": {
  "commandName": "Project",
  "launchBrowser": true,
  "applicationUrl": "https://localhost:7xxx",
  "environmentVariables": {
    "ASPNETCORE_ENVIRONMENT": "Development"
  }
}
```

**Blazor WASM launchSettings.json:**
```json
"https": {
  "commandName": "Project",
  "launchBrowser": true,
  "applicationUrl": "https://localhost:5xxx",
  "environmentVariables": {
    "ASPNETCORE_ENVIRONMENT": "Development"
  }
}
```

### Step 3.2: Run the Applications

1. Start the API project first
2. Start the Blazor WebAssembly project
3. Navigate to `/login` in your browser
4. Click "Sign in with Google"
5. Complete Google authentication
6. You should be redirected back to your app with a valid JWT token

### Step 3.3: Verify Authentication

Check that:
- The token is stored in localStorage
- Protected pages are accessible
- The user's name and email are displayed correctly
- API requests include the Authorization header

---

## Security Best Practices

### 1. HTTPS Requirement
Google OAuth requires HTTPS. For local development:
- Use development certificates: `dotnet dev-certs https --trust`
- Ensure both API and Blazor apps use HTTPS

### 2. Secure Secret Storage
**Never commit secrets to source control!**

**For Development:**
Use User Secrets:
```bash
dotnet user-secrets init
dotnet user-secrets set "GoogleAuth:ClientId" "your-client-id"
dotnet user-secrets set "GoogleAuth:ClientSecret" "your-client-secret"
dotnet user-secrets set "JwtSettings:Secret" "your-secret-key"
```

**For Production:**
- Use Azure Key Vault
- Use AWS Secrets Manager
- Use environment variables
- Use configuration providers

### 3. Token Management
- Implement token refresh logic
- Set appropriate token expiration times
- Clear tokens on logout
- Validate token expiration on the client side

### 4. CORS Configuration
Restrict CORS to specific origins in production:
```csharp
policy.WithOrigins("https://yourdomain.com")
      .AllowAnyMethod()
      .AllowAnyHeader()
      .AllowCredentials();
```

### 5. Additional Security Measures
- Implement rate limiting
- Add CSRF protection
- Use secure cookies for sensitive data
- Validate all user input
- Implement proper error handling without exposing sensitive information
- Enable HSTS (HTTP Strict Transport Security)
- Implement Content Security Policy (CSP)

---

## Troubleshooting

### Common Issues

#### Issue 1: CORS Error
**Error:** "Access to fetch at 'https://localhost:7xxx' has been blocked by CORS policy"

**Solution:**
- Verify CORS policy includes your Blazor app URL
- Ensure `app.UseCors()` is called before `app.UseAuthorization()`
- Check that credentials are allowed in CORS policy

#### Issue 2: Token Not Persisting
**Error:** User is logged out after page refresh

**Solution:**
- Verify localStorage is being used correctly
- Check browser developer tools → Application → Local Storage
- Ensure `GetAuthenticationStateAsync()` is reading from storage

#### Issue 3: Google Redirect Not Working
**Error:** Google login redirects but doesn't return to app

**Solution:**
- Verify redirect URIs in Google Cloud Console match exactly
- Check that both URIs are added (signin and callback)
- Ensure URLs use HTTPS

#### Issue 4: JWT Validation Fails
**Error:** 401 Unauthorized on API calls

**Solution:**
- Verify JWT secret matches on both API and client
- Check token expiration
- Ensure token is being sent in Authorization header
- Validate issuer and audience claims

---

## Additional Features to Implement

### Logout Functionality

Add to `MainLayout.razor` or navigation component:

```razor
@inject IAuthService AuthService
@inject AuthenticationStateProvider AuthStateProvider
@inject NavigationManager Navigation

<AuthorizeView>
    <Authorized>
        <button class="btn btn-outline-danger" @onclick="LogoutAsync">Logout</button>
    </Authorized>
</AuthorizeView>

@code {
    private async Task LogoutAsync()
    {
        await AuthService.Logout();
        
        if (AuthStateProvider is CustomAuthStateProvider customProvider)
        {
            customProvider.NotifyAuthenticationStateChanged();
        }
        
        Navigation.NavigateTo("/login");
    }
}
```

### Token Refresh

Implement automatic token refresh before expiration:

```csharp
public class TokenRefreshService
{
    private readonly IAuthService _authService;
    private readonly HttpClient _httpClient;
    private Timer _timer;

    public TokenRefreshService(IAuthService authService, HttpClient httpClient)
    {
        _authService = authService;
        _httpClient = httpClient;
    }

    public void StartTokenRefresh()
    {
        // Check token every 5 minutes
        _timer = new Timer(async _ => await RefreshTokenIfNeeded(), null, 
                          TimeSpan.Zero, TimeSpan.FromMinutes(5));
    }

    private async Task RefreshTokenIfNeeded()
    {
        var token = await _authService.GetToken();
        if (string.IsNullOrEmpty(token)) return;

        var handler = new JwtSecurityTokenHandler();
        var jwtToken = handler.ReadJwtToken(token);
        
        // Refresh if token expires in less than 10 minutes
        if (jwtToken.ValidTo < DateTime.UtcNow.AddMinutes(10))
        {
            // Call refresh endpoint
            var response = await _httpClient.PostAsync("api/auth/refresh", null);
            if (response.IsSuccessStatusCode)
            {
                var newToken = await response.Content.ReadAsStringAsync();
                await _authService.LoginWithGoogle(newToken);
            }
        }
    }
}
```

---

## Conclusion

You now have a complete Google authentication implementation for your Blazor WebAssembly and ASP.NET Core API application. This setup provides:

- Secure OAuth 2.0 flow with Google
- JWT token-based authentication
- Protected routes and API endpoints
- Persistent authentication state
- Clean separation between frontend and backend

Remember to follow security best practices and never expose sensitive credentials in your code or version control.