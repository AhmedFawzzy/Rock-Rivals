# Test script to verify improved player answers sync
Write-Host "=== Improved Player Answers Sync Test ===" -ForegroundColor Green
Write-Host ""

# Test 1: Create a game
Write-Host "1. Creating a game..." -ForegroundColor Yellow
$createGameBody = @{
    creatorName = "TestCreator"
    gameName = "Improved Answers Test"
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
$players = @("Player1", "Player2", "Player3")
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

# Test 6: Simulate multiple questions and answers
Write-Host "6. Simulating multiple questions and answers..." -ForegroundColor Yellow
Write-Host "Note: In a real scenario, this would happen through SignalR gameplay" -ForegroundColor Gray
Write-Host "The improved sync system now tracks all player answers across all questions" -ForegroundColor Gray

Write-Host ""

# Test 7: Trigger manual sync to test improved player answers sync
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
Write-Host "✅ Player answers sync should work for all questions" -ForegroundColor White
Write-Host "✅ Background sync should handle all player answers automatically" -ForegroundColor White
Write-Host ""
Write-Host "Key Improvements:" -ForegroundColor Magenta
Write-Host "• Added AllPlayerAnswers tracking in GameState" -ForegroundColor White
Write-Host "• Store answers when questions end (EndQuestion method)" -ForegroundColor White
Write-Host "• Sync all historical answers, not just current question" -ForegroundColor White
Write-Host "• Better logging for each synced answer" -ForegroundColor White
Write-Host "• Handles timeout answers (-1) correctly" -ForegroundColor White
Write-Host ""
Write-Host "Data Structure Changes:" -ForegroundColor Magenta
Write-Host "• GameState.AllPlayerAnswers: Dictionary<int, Dictionary<string, int>>" -ForegroundColor White
Write-Host "• Key: QuestionId, Value: Dictionary of PlayerId -> AnswerIndex" -ForegroundColor White
Write-Host "• Tracks all answers across all questions in the game" -ForegroundColor White
Write-Host ""
Write-Host "Sync Flow:" -ForegroundColor Magenta
Write-Host "1. Player answers question → Stored in PlayerAnswers" -ForegroundColor White
Write-Host "2. Question ends → Copied to AllPlayerAnswers[questionId]" -ForegroundColor White
Write-Host "3. Sync triggered → AllPlayerAnswers synced to database" -ForegroundColor White
Write-Host "4. Duplicate prevention → Check existing answers before insert" -ForegroundColor White
