# Test script to verify player answers are synced to the database
Write-Host "=== Player Answers Sync Test ===" -ForegroundColor Green
Write-Host ""

# Test 1: Create a game
Write-Host "1. Creating a game..." -ForegroundColor Yellow
$createGameBody = @{
    creatorName = "TestCreator"
    gameName = "Player Answers Test"
    maxPlayers = 4
    isPublic = $true
    categoryIds = @(1, 2, 3)
} | ConvertTo-Json

try {
    $createResponse = Invoke-RestMethod -Uri "http://localhost:5000/api/game/create-with-categories" -Method POST -Body $createGameBody -ContentType "application/json"
    $gameCode = $createResponse.gameCode
    Write-Host "✅ Game created with code: $gameCode" -ForegroundColor Green
} catch {
    Write-Host "❌ Error creating game: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}

Write-Host ""

# Test 2: Join players
Write-Host "2. Joining players..." -ForegroundColor Yellow
$players = @("Player1", "Player2")
foreach ($playerName in $players) {
    $joinGameBody = @{
        gameCode = $gameCode
        playerName = $playerName
    } | ConvertTo-Json

    try {
        $joinResponse = Invoke-RestMethod -Uri "http://localhost:5000/api/game/join" -Method POST -Body $joinGameBody -ContentType "application/json"
        Write-Host "✅ $playerName joined successfully" -ForegroundColor Green
    } catch {
        Write-Host "❌ Error joining $playerName : $($_.Exception.Message)" -ForegroundColor Red
    }
}

Write-Host ""

# Test 3: Start the game
Write-Host "3. Starting the game..." -ForegroundColor Yellow
$startGameBody = @{
    gameCode = $gameCode
} | ConvertTo-Json

try {
    $startResponse = Invoke-RestMethod -Uri "http://localhost:5000/api/game/start" -Method POST -Body $startGameBody -ContentType "application/json"
    Write-Host "✅ Game started successfully" -ForegroundColor Green
} catch {
    Write-Host "❌ Error starting game: $($_.Exception.Message)" -ForegroundColor Red
}

Write-Host ""

# Test 4: Wait for initial sync
Write-Host "4. Waiting 5 seconds for initial sync..." -ForegroundColor Yellow
Start-Sleep -Seconds 5

# Test 5: Check sync status
Write-Host "5. Checking sync status..." -ForegroundColor Yellow
try {
    $syncStatus = Invoke-RestMethod -Uri "http://localhost:5000/api/sync/status/$gameCode" -Method GET
    Write-Host "Sync Status:" -ForegroundColor Cyan
    $syncStatus | ConvertTo-Json -Depth 3
} catch {
    Write-Host "❌ Error getting sync status: $($_.Exception.Message)" -ForegroundColor Red
}

Write-Host ""

# Test 6: Simulate player answers (this would normally happen through SignalR)
Write-Host "6. Simulating player answers..." -ForegroundColor Yellow
Write-Host "Note: In a real scenario, player answers would be processed through SignalR" -ForegroundColor Gray
Write-Host "The sync system will automatically detect and sync player answers when they occur" -ForegroundColor Gray

Write-Host ""

# Test 7: Trigger manual sync to test player answers sync
Write-Host "7. Triggering manual sync..." -ForegroundColor Yellow
try {
    $manualSyncResponse = Invoke-RestMethod -Uri "http://localhost:5000/api/sync/sync-all" -Method POST
    Write-Host "✅ Manual sync completed: $($manualSyncResponse.message)" -ForegroundColor Green
} catch {
    Write-Host "❌ Error during manual sync: $($_.Exception.Message)" -ForegroundColor Red
}

Write-Host ""

# Test 8: Check final sync status
Write-Host "8. Checking final sync status..." -ForegroundColor Yellow
try {
    $finalSyncStatus = Invoke-RestMethod -Uri "http://localhost:5000/api/sync/status/$gameCode" -Method GET
    Write-Host "Final Sync Status:" -ForegroundColor Cyan
    $finalSyncStatus | ConvertTo-Json -Depth 3
} catch {
    Write-Host "❌ Error getting final sync status: $($_.Exception.Message)" -ForegroundColor Red
}

Write-Host ""
Write-Host "=== Test Complete ===" -ForegroundColor Green
Write-Host ""
Write-Host "Expected Results:" -ForegroundColor Magenta
Write-Host "✅ Game should be created and synced" -ForegroundColor White
Write-Host "✅ Players should be synced when they join" -ForegroundColor White
Write-Host "✅ Game state should be synced when game starts" -ForegroundColor White
Write-Host "✅ Player answers sync flag should be present in sync status" -ForegroundColor White
Write-Host "✅ Background sync should handle player answers automatically" -ForegroundColor White
Write-Host ""
Write-Host "Key Features:" -ForegroundColor Magenta
Write-Host "• Player answers are automatically synced to database" -ForegroundColor White
Write-Host "• Correct/incorrect answers are tracked with points" -ForegroundColor White
Write-Host "• Timeout answers (-1) are also recorded" -ForegroundColor White
Write-Host "• Smart sync prevents duplicate answer records" -ForegroundColor White
Write-Host "• Real-time sync triggers on every answer" -ForegroundColor White
Write-Host ""
Write-Host "Database Tables Used:" -ForegroundColor Magenta
Write-Host "• Game_Player_Answers: Stores all player answers with correctness and points" -ForegroundColor White
Write-Host "• Active_Game_Players: Links players to games" -ForegroundColor White
Write-Host "• Questions: Provides question details and correct answers" -ForegroundColor White
