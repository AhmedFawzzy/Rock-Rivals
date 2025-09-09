# Test script to verify circular dependency is resolved
Write-Host "=== Circular Dependency Fix Test ===" -ForegroundColor Green
Write-Host ""

# Test 1: Try to start the application (this will fail if circular dependency exists)
Write-Host "1. Testing application startup..." -ForegroundColor Yellow
Write-Host "If the application starts without circular dependency errors, the fix is successful" -ForegroundColor Gray

Write-Host ""

# Test 2: Test basic API endpoints
Write-Host "2. Testing basic API endpoints..." -ForegroundColor Yellow

# Test categories endpoint
try {
    $categoriesResponse = Invoke-RestMethod -Uri "http://localhost:5000/api/category" -Method GET
    Write-Host "✅ Categories endpoint working" -ForegroundColor Green
} catch {
    Write-Host "❌ Categories endpoint failed: $($_.Exception.Message)" -ForegroundColor Red
}

# Test sync status endpoint
try {
    $syncResponse = Invoke-RestMethod -Uri "http://localhost:5000/api/sync/status" -Method GET
    Write-Host "✅ Sync status endpoint working" -ForegroundColor Green
} catch {
    Write-Host "❌ Sync status endpoint failed: $($_.Exception.Message)" -ForegroundColor Red
}

Write-Host ""

# Test 3: Test game creation (this involves multiple services)
Write-Host "3. Testing game creation (multiple services interaction)..." -ForegroundColor Yellow
$createGameBody = @{
    creatorName = "TestCreator"
    gameName = "Dependency Test"
    maxPlayers = 4
    isPublic = $true
    categoryIds = @(1, 2, 3)
} | ConvertTo-Json

try {
    $createResponse = Invoke-RestMethod -Uri "http://localhost:5000/api/game/create-with-categories" -Method POST -Body $createGameBody -ContentType "application/json"
    Write-Host "✅ Game creation working (all services can be instantiated)" -ForegroundColor Green
    Write-Host "Game created with code: $($createResponse.gameCode)" -ForegroundColor Cyan
} catch {
    Write-Host "❌ Game creation failed: $($_.Exception.Message)" -ForegroundColor Red
}

Write-Host ""

# Test 4: Test sync functionality
Write-Host "4. Testing sync functionality..." -ForegroundColor Yellow
try {
    $syncResponse = Invoke-RestMethod -Uri "http://localhost:5000/api/sync/sync-all" -Method POST
    Write-Host "✅ Sync functionality working" -ForegroundColor Green
    Write-Host "Sync response: $($syncResponse.message)" -ForegroundColor Cyan
} catch {
    Write-Host "❌ Sync functionality failed: $($_.Exception.Message)" -ForegroundColor Red
}

Write-Host ""
Write-Host "=== Test Complete ===" -ForegroundColor Green
Write-Host ""
Write-Host "Expected Results:" -ForegroundColor Magenta
Write-Host "✅ Application should start without circular dependency errors" -ForegroundColor White
Write-Host "✅ All API endpoints should work" -ForegroundColor White
Write-Host "✅ Game creation should work (involves multiple services)" -ForegroundColor White
Write-Host "✅ Sync functionality should work" -ForegroundColor White
Write-Host ""
Write-Host "Key Fixes Applied:" -ForegroundColor Magenta
Write-Host "• Removed IQuestionService dependency from CacheToDatabaseSyncService" -ForegroundColor White
Write-Host "• Removed ICacheToDatabaseSyncService dependency from QuestionService" -ForegroundColor White
Write-Host "• Moved sync triggers to GameStateService (which already had sync service)" -ForegroundColor White
Write-Host "• Used IRockRivalsService for question data in sync service" -ForegroundColor White
Write-Host ""
Write-Host "Dependency Chain (Fixed):" -ForegroundColor Magenta
Write-Host "QuestionService → IRockRivalsService (no circular dependency)" -ForegroundColor White
Write-Host "CacheToDatabaseSyncService → IRockRivalsService (no circular dependency)" -ForegroundColor White
Write-Host "GameStateService → ICacheToDatabaseSyncService (one-way dependency)" -ForegroundColor White
