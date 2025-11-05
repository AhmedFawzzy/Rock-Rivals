# Diagnostic script for Google Authentication 500 error in production
# This script helps identify the root cause of the production issue

param(
    [Parameter(Mandatory=$true)]
    [string]$BaseUrl,
    
    [Parameter(Mandatory=$true)]
    [string]$GoogleIdToken,
    
    [switch]$Verbose
)

Write-Host "🔍 Diagnosing Google Authentication Issue..." -ForegroundColor Yellow
Write-Host "Base URL: $BaseUrl" -ForegroundColor Cyan

$headers = @{
    "Content-Type" = "application/json"
    "Accept" = "application/json"
}

# Test 1: Check if the API endpoint is reachable
Write-Host "`n1. Testing API endpoint accessibility..." -ForegroundColor Green
try {
    $healthCheck = Invoke-RestMethod -Uri "$BaseUrl/" -Method GET -TimeoutSec 10
    Write-Host "✓ API is reachable" -ForegroundColor Green
    Write-Host "Response: $healthCheck" -ForegroundColor White
} catch {
    Write-Host "✗ API endpoint not reachable: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host "Check if the server is running and the URL is correct" -ForegroundColor Yellow
    return
}

# Test 2: Test with invalid token to see error handling
Write-Host "`n2. Testing error handling with invalid token..." -ForegroundColor Green
$invalidTokenData = @{
    IdToken = "invalid_token_test"
} | ConvertTo-Json

try {
    $response = Invoke-RestMethod -Uri "$BaseUrl/api/v2/login/google-token-login" -Method POST -Headers $headers -Body $invalidTokenData -ErrorAction Stop
    Write-Host "⚠️ Unexpected success with invalid token" -ForegroundColor Yellow
} catch {
    $statusCode = $_.Exception.Response.StatusCode.value__
    $errorBody = $_.ErrorDetails.Message
    
    Write-Host "Status Code: $statusCode" -ForegroundColor Cyan
    Write-Host "Error Response: $errorBody" -ForegroundColor White
    
    if ($statusCode -eq 400) {
        Write-Host "✓ Error handling working correctly (400 Bad Request)" -ForegroundColor Green
    } elseif ($statusCode -eq 500) {
        Write-Host "✗ Server error with invalid token - this indicates a deeper issue" -ForegroundColor Red
        Write-Host "Possible causes:" -ForegroundColor Yellow
        Write-Host "  - Missing Google API configuration" -ForegroundColor White
        Write-Host "  - Database connection issues" -ForegroundColor White
        Write-Host "  - Missing dependencies or NuGet packages" -ForegroundColor White
    }
}

# Test 3: Test with the actual Google token
Write-Host "`n3. Testing with provided Google ID token..." -ForegroundColor Green
$tokenData = @{
    IdToken = $GoogleIdToken
} | ConvertTo-Json

try {
    if ($Verbose) {
        Write-Host "Request Body: $tokenData" -ForegroundColor Gray
    }
    
    $response = Invoke-RestMethod -Uri "$BaseUrl/api/v2/login/google-token-login" -Method POST -Headers $headers -Body $tokenData -ErrorAction Stop
    Write-Host "✓ Google authentication successful!" -ForegroundColor Green
    Write-Host "User: $($response.user.email)" -ForegroundColor Cyan
} catch {
    $statusCode = $_.Exception.Response.StatusCode.value__
    $errorBody = $_.ErrorDetails.Message
    
    Write-Host "✗ Google authentication failed" -ForegroundColor Red
    Write-Host "Status Code: $statusCode" -ForegroundColor Cyan
    Write-Host "Error Response: $errorBody" -ForegroundColor White
    
    if ($statusCode -eq 500) {
        Write-Host "`n🔍 500 Error Analysis:" -ForegroundColor Yellow
        Write-Host "Common causes for 500 errors in Google authentication:" -ForegroundColor White
        Write-Host "1. Missing Google.Apis.Auth NuGet package" -ForegroundColor Gray
        Write-Host "2. Invalid Google Client ID configuration" -ForegroundColor Gray
        Write-Host "3. Database connection string issues" -ForegroundColor Gray
        Write-Host "4. Missing database tables (AspNetUsers, etc.)" -ForegroundColor Gray
        Write-Host "5. JWT configuration problems" -ForegroundColor Gray
        Write-Host "6. Network connectivity to Google's servers" -ForegroundColor Gray
        Write-Host "7. SSL/TLS certificate issues" -ForegroundColor Gray
        
        Write-Host "`n📋 Recommended debugging steps:" -ForegroundColor Yellow
        Write-Host "1. Check server logs for detailed error messages" -ForegroundColor White
        Write-Host "2. Verify Google.Apis.Auth package is installed" -ForegroundColor White
        Write-Host "3. Test database connectivity" -ForegroundColor White
        Write-Host "4. Validate Google Client ID in production config" -ForegroundColor White
        Write-Host "5. Check if identity tables exist in production database" -ForegroundColor White
    }
}

# Test 4: Check configuration endpoints (if available)
Write-Host "`n4. Testing configuration..." -ForegroundColor Green
try {
    # Try to get some basic info about the API
    $configTest = Invoke-RestMethod -Uri "$BaseUrl/api/auth/me" -Method GET -Headers $headers -ErrorAction SilentlyContinue
} catch {
    # This is expected to fail without authentication
}

Write-Host "`n🔧 Additional Troubleshooting Tips:" -ForegroundColor Yellow
Write-Host "1. Compare appsettings.json between local and production" -ForegroundColor White
Write-Host "2. Ensure all environment variables are set correctly" -ForegroundColor White
Write-Host "3. Check if the Google Client ID is configured for the production domain" -ForegroundColor White
Write-Host "4. Verify the production server can reach Google's authentication servers" -ForegroundColor White
Write-Host "5. Check if the database connection string is correct for production" -ForegroundColor White

Write-Host "`nDiagnostic completed!" -ForegroundColor Green
