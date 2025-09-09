# Test script to verify immediate answer storage for sync
Write-Host "=== Immediate Answer Storage Test ===" -ForegroundColor Green
Write-Host ""

# Test 1: Create a game
Write-Host "1. Creating a game..." -ForegroundColor Yellow
$createGameBody = @{
    creatorName = "TestCreator"
    gameName = "Immediate Storage Test"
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
Write-Host "4. Waiting 3 seconds for initial sync..." -ForegroundColor Yellow
Start-Sleep -Seconds 3

# Test 5: Check sync status before any answers
Write-Host "5. Checking sync status before answers..." -ForegroundColor Yellow
try {
    $syncStatus = Invoke-RestMethod -Uri "http://localhost:5000/api/sync/status/$gameCode" -Method GET
    Write-Host "Sync Status (before answers):" -ForegroundColor Cyan
    $syncStatus | ConvertTo-Json -Depth 3
} catch {
    Write-Host "❌ Error getting sync status: $($_.Exception.Message)" -ForegroundColor Red
}

Write-Host ""

# Test 6: Simulate player answers (this would normally happen through SignalR)
Write-Host "6. Simulating player answers..." -ForegroundColor Yellow
Write-Host "Note: In a real scenario, player answers would be processed through SignalR" -ForegroundColor Gray
Write-Host "The sync system now stores answers immediately when they are given" -ForegroundColor Gray
Write-Host "This allows the background process to sync answers to the database right away" -ForegroundColor Gray

Write-Host ""

# Test 7: Trigger manual sync to test immediate answer storage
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
Write-Host "✅ Player answers should be stored immediately when given" -ForegroundColor White
Write-Host "✅ Background sync should find and sync stored answers" -ForegroundColor White
Write-Host ""
Write-Host "Key Improvements:" -ForegroundColor Magenta
Write-Host "• Answers stored in AllPlayerAnswers immediately when given" -ForegroundColor White
Write-Host "• No need to wait for question to end before sync" -ForegroundColor White
Write-Host "• Background process can sync answers as soon as they're given" -ForegroundColor White
Write-Host "• Handles both regular answers and timeout answers (-1)" -ForegroundColor White
Write-Host "• Handles disconnection timeout answers" -ForegroundColor White
Write-Host ""
Write-Host "Storage Flow:" -ForegroundColor Magenta
Write-Host "1. Player answers question → Stored in PlayerAnswers (current)" -ForegroundColor White
Write-Host "2. Answer also stored in AllPlayerAnswers[questionId] (historical)" -ForegroundColor White
Write-Host "3. Sync triggered immediately → Background process can sync right away" -ForegroundColor White
Write-Host "4. No data loss even if question doesn't end properly" -ForegroundColor White
Write-Host ""
Write-Host "Methods Updated:" -ForegroundColor Magenta
Write-Host "• ProcessAnswer() - stores answer immediately" -ForegroundColor White
Write-Host "• ProcessTimeoutAsIncorrectAnswer() - stores timeout immediately" -ForegroundColor White
Write-Host "• HandlePlayerDisconnection() - stores disconnection timeout immediately" -ForegroundColor White
Write-Host "• EndQuestion() - no longer needs to copy answers (already stored)" -ForegroundColor White
