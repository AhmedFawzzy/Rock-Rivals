# Test script for Google and Apple token-based authentication endpoints
# This script tests the new token-based login endpoints

$baseUrl = "https://localhost:7001"
$apiUrl = "$baseUrl/api/v2/login"

Write-Host "=== Testing Token-Based Authentication Endpoints ===" -ForegroundColor Green
Write-Host ""

# Test 1: Google Token Login (with invalid token - should fail)
Write-Host "Test 1: Google Token Login (Invalid Token)" -ForegroundColor Yellow
try {
    $googlePayload = @{
        idToken = "invalid_google_token_for_testing"
    } | ConvertTo-Json

    $response = Invoke-RestMethod -Uri "$apiUrl/google-token-login" -Method POST -Body $googlePayload -ContentType "application/json" -ErrorAction Stop
    Write-Host "Unexpected success: $($response | ConvertTo-Json)" -ForegroundColor Red
}
catch {
    $errorResponse = $_.Exception.Response
    if ($errorResponse) {
        $statusCode = $errorResponse.StatusCode
        Write-Host "Expected error occurred - Status: $statusCode" -ForegroundColor Green
    }
    else {
        Write-Host "Expected error occurred: $($_.Exception.Message)" -ForegroundColor Green
    }
}

Write-Host ""

# Test 2: Apple Token Login (with invalid token - should fail)
Write-Host "Test 2: Apple Token Login (Invalid Token)" -ForegroundColor Yellow
try {
    $applePayload = @{
        idToken = "invalid_apple_token_for_testing"
    } | ConvertTo-Json

    $response = Invoke-RestMethod -Uri "$apiUrl/apple-token-login" -Method POST -Body $applePayload -ContentType "application/json" -ErrorAction Stop
    Write-Host "Unexpected success: $($response | ConvertTo-Json)" -ForegroundColor Red
}
catch {
    $errorResponse = $_.Exception.Response
    if ($errorResponse) {
        $statusCode = $errorResponse.StatusCode
        Write-Host "Expected error occurred - Status: $statusCode" -ForegroundColor Green
    }
    else {
        Write-Host "Expected error occurred: $($_.Exception.Message)" -ForegroundColor Green
    }
}

Write-Host ""

# Test 3: Google Token Login (missing token - should fail)
Write-Host "Test 3: Google Token Login (Missing Token)" -ForegroundColor Yellow
try {
    $emptyPayload = @{} | ConvertTo-Json

    $response = Invoke-RestMethod -Uri "$apiUrl/google-token-login" -Method POST -Body $emptyPayload -ContentType "application/json" -ErrorAction Stop
    Write-Host "Unexpected success: $($response | ConvertTo-Json)" -ForegroundColor Red
}
catch {
    $errorResponse = $_.Exception.Response
    if ($errorResponse) {
        $statusCode = $errorResponse.StatusCode
        Write-Host "Expected error occurred - Status: $statusCode" -ForegroundColor Green
    }
    else {
        Write-Host "Expected error occurred: $($_.Exception.Message)" -ForegroundColor Green
    }
}

Write-Host ""

# Test 4: Apple Token Login (missing token - should fail)
Write-Host "Test 4: Apple Token Login (Missing Token)" -ForegroundColor Yellow
try {
    $emptyPayload = @{} | ConvertTo-Json

    $response = Invoke-RestMethod -Uri "$apiUrl/apple-token-login" -Method POST -Body $emptyPayload -ContentType "application/json" -ErrorAction Stop
    Write-Host "Unexpected success: $($response | ConvertTo-Json)" -ForegroundColor Red
}
catch {
    $errorResponse = $_.Exception.Response
    if ($errorResponse) {
        $statusCode = $errorResponse.StatusCode
        Write-Host "Expected error occurred - Status: $statusCode" -ForegroundColor Green
    }
    else {
        Write-Host "Expected error occurred: $($_.Exception.Message)" -ForegroundColor Green
    }
}

Write-Host ""

# Test 5: Test endpoint availability
Write-Host "Test 5: Testing Endpoint Availability" -ForegroundColor Yellow
try {
    # Test Google endpoint
    $googleTestPayload = @{ idToken = "test" } | ConvertTo-Json
    $googleResponse = Invoke-WebRequest -Uri "$apiUrl/google-token-login" -Method POST -Body $googleTestPayload -ContentType "application/json" -ErrorAction Stop
    Write-Host "Google endpoint is available - Status: $($googleResponse.StatusCode)" -ForegroundColor Green
}
catch {
    Write-Host "Google endpoint error: $($_.Exception.Message)" -ForegroundColor Red
}

try {
    # Test Apple endpoint
    $appleTestPayload = @{ idToken = "test" } | ConvertTo-Json
    $appleResponse = Invoke-WebRequest -Uri "$apiUrl/apple-token-login" -Method POST -Body $appleTestPayload -ContentType "application/json" -ErrorAction Stop
    Write-Host "Apple endpoint is available - Status: $($appleResponse.StatusCode)" -ForegroundColor Green
}
catch {
    Write-Host "Apple endpoint error: $($_.Exception.Message)" -ForegroundColor Red
}

Write-Host ""
Write-Host "=== Token Authentication Endpoint Tests Complete ===" -ForegroundColor Green
Write-Host ""
Write-Host "Note: To test with real tokens, you would need:" -ForegroundColor Cyan
Write-Host "1. A valid Google ID token from Google Sign-In" -ForegroundColor Cyan
Write-Host "2. A valid Apple ID token from Apple Sign-In" -ForegroundColor Cyan
Write-Host "3. The database schema updated with the OAuth fields" -ForegroundColor Cyan
Write-Host ""
Write-Host "To update the database schema, run:" -ForegroundColor Yellow
Write-Host "sqlcmd -S your_server -d your_database -i update_identity_tables_for_oauth.sql" -ForegroundColor Yellow
