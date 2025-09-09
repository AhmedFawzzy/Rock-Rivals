# Test Custom Identity Implementation
Write-Host "Testing Custom Identity Implementation..." -ForegroundColor Green

$baseUrl = "https://localhost:7298"

try {
    Write-Host "Testing API health..." -ForegroundColor Yellow
    $response = Invoke-RestMethod -Uri "$baseUrl/" -Method GET
    Write-Host "API is running: $response" -ForegroundColor Green
}
catch {
    Write-Host "API is not running. Please start the backend first." -ForegroundColor Red
    Write-Host "Run: cd 'Rock Rivals BackEnd'; dotnet run" -ForegroundColor Yellow
    exit 1
}

# Test user registration
Write-Host "`nTesting user registration..." -ForegroundColor Yellow
$registerData = @{
    email = "test@example.com"
    password = "Test123!"
    displayName = "Test User"
} | ConvertTo-Json

try {
    $registerResponse = Invoke-RestMethod -Uri "$baseUrl/api/auth/register" -Method POST -Body $registerData -ContentType "application/json"
    Write-Host "Registration successful!" -ForegroundColor Green
    Write-Host "User ID: $($registerResponse.user.id)" -ForegroundColor Cyan
    Write-Host "Token: $($registerResponse.token.Substring(0, 20))..." -ForegroundColor Cyan
    
    $token = $registerResponse.token
}
catch {
    Write-Host "Registration failed: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host "Response: $($_.Exception.Response)" -ForegroundColor Red
}

# Test user login
Write-Host "`nTesting user login..." -ForegroundColor Yellow
$loginData = @{
    email = "test@example.com"
    password = "Test123!"
} | ConvertTo-Json

try {
    $loginResponse = Invoke-RestMethod -Uri "$baseUrl/api/auth/login" -Method POST -Body $loginData -ContentType "application/json"
    Write-Host "Login successful!" -ForegroundColor Green
    Write-Host "User ID: $($loginResponse.user.id)" -ForegroundColor Cyan
    Write-Host "Token: $($loginResponse.token.Substring(0, 20))..." -ForegroundColor Cyan
    
    $token = $loginResponse.token
}
catch {
    Write-Host "Login failed: $($_.Exception.Message)" -ForegroundColor Red
}

# Test authenticated endpoint
if ($token) {
    Write-Host "`nTesting authenticated endpoint..." -ForegroundColor Yellow
    $headers = @{
        "Authorization" = "Bearer $token"
    }
    
    try {
        $meResponse = Invoke-RestMethod -Uri "$baseUrl/api/auth/me" -Method GET -Headers $headers
        Write-Host "Authenticated request successful!" -ForegroundColor Green
        Write-Host "User: $($meResponse.displayName) ($($meResponse.email))" -ForegroundColor Cyan
    }
    catch {
        Write-Host "Authenticated request failed: $($_.Exception.Message)" -ForegroundColor Red
    }
}

Write-Host "`nCustom Identity implementation test completed!" -ForegroundColor Green
Write-Host "`nNext steps:" -ForegroundColor Cyan
Write-Host "1. Start the frontend: cd 'Rock Rivals Client'; dotnet run" -ForegroundColor White
Write-Host "2. Test the full authentication flow in the web app" -ForegroundColor White
Write-Host "3. Test game creation and reconnection with authenticated users" -ForegroundColor White
