# Test Database Connection for Rock Rivals Identity
Write-Host "Testing database connection..." -ForegroundColor Green

# Test the API endpoint to see if Identity is working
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

try {
    Write-Host "Testing Identity endpoint..." -ForegroundColor Yellow
    $response = Invoke-RestMethod -Uri "$baseUrl/api/auth/me" -Method GET
    Write-Host "Identity endpoint is working" -ForegroundColor Green
}
catch {
    Write-Host "Identity endpoint error (expected if not authenticated): $($_.Exception.Message)" -ForegroundColor Yellow
}

Write-Host "`nNext steps:" -ForegroundColor Cyan
Write-Host "1. Make sure you've run the create_identity_tables.sql script in your database" -ForegroundColor White
Write-Host "2. Start the backend: cd 'Rock Rivals BackEnd'; dotnet run" -ForegroundColor White
Write-Host "3. Start the frontend: cd 'Rock Rivals Client'; dotnet run" -ForegroundColor White
Write-Host "4. Test registration and login in the web app" -ForegroundColor White
