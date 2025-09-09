# Test script to verify player reconnection functionality
Write-Host "=== Player Reconnection Test ===" -ForegroundColor Green
Write-Host ""

# Predefined player IDs for testing
$predefinedPlayerIds = @(
    "4453a3ef-627b-4dcc-aa74-5da11d2c92ad",
    "71bfa1fc-2c10-4996-abc0-86c2a7e4f2e0",
    "c115f4c7-1dbe-4159-9c52-0d8aace8e9d9"
)

Write-Host "Testing with predefined player IDs:" -ForegroundColor Cyan
foreach ($id in $predefinedPlayerIds) {
    Write-Host "  - $id" -ForegroundColor White
}
Write-Host ""

# Test 1: Check for active games for each predefined player
Write-Host "1. Checking for active games for each predefined player..." -ForegroundColor Yellow
foreach ($playerId in $predefinedPlayerIds) {
    Write-Host "Checking player: $playerId" -ForegroundColor Gray
    
    try {
        $response = Invoke-RestMethod -Uri "http://localhost:5000/api/player/check-active-game/$playerId" -Method GET
        if ($response.hasActiveGame) {
            Write-Host "✅ Player $playerId has active game:" -ForegroundColor Green
            Write-Host "   Game Code: $($response.gameCode)" -ForegroundColor White
            Write-Host "   Game Title: $($response.gameTitle)" -ForegroundColor White
            Write-Host "   Game Status: $($response.gameStatus)" -ForegroundColor White
            Write-Host "   Player Name: $($response.player.playerName)" -ForegroundColor White
            Write-Host "   Points: $($response.player.points)" -ForegroundColor White
        } else {
            Write-Host "❌ Player $playerId has no active game" -ForegroundColor Red
        }
    } catch {
        Write-Host "❌ Error checking player $playerId : $($_.Exception.Message)" -ForegroundColor Red
    }
    Write-Host ""
}

# Test 2: Test reconnection endpoint
Write-Host "2. Testing reconnection endpoint..." -ForegroundColor Yellow
foreach ($playerId in $predefinedPlayerIds) {
    Write-Host "Testing reconnection for player: $playerId" -ForegroundColor Gray
    
    try {
        $response = Invoke-RestMethod -Uri "http://localhost:5000/api/player/reconnect/$playerId" -Method GET
        if ($response.canReconnect) {
            Write-Host "✅ Player $playerId can reconnect:" -ForegroundColor Green
            Write-Host "   Game Code: $($response.gameCode)" -ForegroundColor White
            Write-Host "   Game Title: $($response.gameTitle)" -ForegroundColor White
            Write-Host "   Player Name: $($response.player.playerName)" -ForegroundColor White
            Write-Host "   Message: $($response.message)" -ForegroundColor White
        } else {
            Write-Host "❌ Player $playerId cannot reconnect: $($response.message)" -ForegroundColor Red
        }
    } catch {
        Write-Host "❌ Error testing reconnection for player $playerId : $($_.Exception.Message)" -ForegroundColor Red
    }
    Write-Host ""
}

# Test 3: Create a game with one of the predefined IDs to test the flow
Write-Host "3. Creating a test game to verify reconnection flow..." -ForegroundColor Yellow
$testPlayerId = $predefinedPlayerIds[0]
$testPlayerName = "TestPlayer1"

Write-Host "Creating game with player: $testPlayerName (ID: $testPlayerId)" -ForegroundColor Gray

try {
    $createGameBody = @{
        creatorName = $testPlayerName
        gameName = "Reconnection Test Game"
        maxPlayers = 4
        isPublic = $true
        categoryIds = @(1, 2, 3)
    } | ConvertTo-Json

    $createResponse = Invoke-RestMethod -Uri "http://localhost:5000/api/game/create-with-categories" -Method POST -Body $createGameBody -ContentType "application/json"
    $gameCode = $createResponse.gameCode
    Write-Host "✅ Game created with code: $gameCode" -ForegroundColor Green
    
    # Wait a moment for the game to be synced
    Start-Sleep -Seconds 2
    
    # Now check if the player has an active game
    Write-Host "Checking if player now has an active game..." -ForegroundColor Gray
    $activeGameResponse = Invoke-RestMethod -Uri "http://localhost:5000/api/player/check-active-game/$testPlayerId" -Method GET
    
    if ($activeGameResponse.hasActiveGame) {
        Write-Host "✅ Player now has active game after creation:" -ForegroundColor Green
        Write-Host "   Game Code: $($activeGameResponse.gameCode)" -ForegroundColor White
        Write-Host "   Game Title: $($activeGameResponse.gameTitle)" -ForegroundColor White
        Write-Host "   Player Name: $($activeGameResponse.player.playerName)" -ForegroundColor White
    } else {
        Write-Host "❌ Player still has no active game after creation" -ForegroundColor Red
    }
    
} catch {
    Write-Host "❌ Error creating test game: $($_.Exception.Message)" -ForegroundColor Red
}

Write-Host ""

# Test 4: Test with invalid player ID
Write-Host "4. Testing with invalid player ID..." -ForegroundColor Yellow
try {
    $response = Invoke-RestMethod -Uri "http://localhost:5000/api/player/check-active-game/invalid-id" -Method GET
    if ($response.hasActiveGame) {
        Write-Host "❌ Unexpected: Invalid player ID has active game" -ForegroundColor Red
    } else {
        Write-Host "✅ Correctly returned no active game for invalid player ID" -ForegroundColor Green
    }
} catch {
    Write-Host "❌ Error testing invalid player ID: $($_.Exception.Message)" -ForegroundColor Red
}

Write-Host ""

# Test 5: Test with empty player ID
Write-Host "5. Testing with empty player ID..." -ForegroundColor Yellow
try {
    $response = Invoke-RestMethod -Uri "http://localhost:5000/api/player/check-active-game/" -Method GET
    Write-Host "❌ Unexpected: Empty player ID should return error" -ForegroundColor Red
} catch {
    Write-Host "✅ Correctly returned error for empty player ID: $($_.Exception.Message)" -ForegroundColor Green
}

Write-Host ""
Write-Host "=== Test Complete ===" -ForegroundColor Green
Write-Host ""
Write-Host "Expected Results:" -ForegroundColor Magenta
Write-Host "✅ Players with active games should be detected" -ForegroundColor White
Write-Host "✅ Reconnection information should be provided" -ForegroundColor White
Write-Host "✅ Invalid player IDs should return appropriate responses" -ForegroundColor White
Write-Host "✅ New games should be detected as active games" -ForegroundColor White
Write-Host ""
Write-Host "API Endpoints Tested:" -ForegroundColor Magenta
Write-Host "• GET /api/player/check-active-game/{playerId}" -ForegroundColor White
Write-Host "• GET /api/player/reconnect/{playerId}" -ForegroundColor White
Write-Host ""
Write-Host "Client-Side Features:" -ForegroundColor Magenta
Write-Host "• Automatic checking for active games on app load" -ForegroundColor White
Write-Host "• UI to display active game information" -ForegroundColor White
Write-Host "• Reconnection button to rejoin active games" -ForegroundColor White
Write-Host "• Option to start new game instead of reconnecting" -ForegroundColor White
Write-Host ""
Write-Host "Database Integration:" -ForegroundColor Magenta
Write-Host "• New stored procedure: check-player-active-game" -ForegroundColor White
Write-Host "• Joins Rock_Rivals_Active_Games and Rock_Rivals_Active_Game_Players" -ForegroundColor White
Write-Host "• Filters for active, non-completed games with non-left players" -ForegroundColor White
