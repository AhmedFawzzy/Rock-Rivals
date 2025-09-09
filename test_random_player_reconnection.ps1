# Test script to verify random player selection and reconnection functionality
Write-Host "=== Random Player Reconnection Test ===" -ForegroundColor Green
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

# Test 1: Create a game with one of the predefined IDs to simulate an active game
Write-Host "1. Creating a test game to simulate active player..." -ForegroundColor Yellow
$testPlayerId = $predefinedPlayerIds[0]
$testPlayerName = "RandomTestPlayer"

Write-Host "Creating game with player: $testPlayerName (ID: $testPlayerId)" -ForegroundColor Gray

try {
    $createGameBody = @{
        creatorName = $testPlayerName
        gameName = "Random Player Test Game"
        maxPlayers = 4
        isPublic = $true
        categoryIds = @(1, 2, 3)
    } | ConvertTo-Json

    $createResponse = Invoke-RestMethod -Uri "http://localhost:5000/api/game/create-with-categories" -Method POST -Body $createGameBody -ContentType "application/json"
    $gameCode = $createResponse.gameCode
    Write-Host "✅ Game created with code: $gameCode" -ForegroundColor Green
    
    # Wait for sync
    Start-Sleep -Seconds 3
    
} catch {
    Write-Host "❌ Error creating test game: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}

# Test 2: Simulate random player selection by checking each predefined ID
Write-Host ""
Write-Host "2. Simulating random player selection..." -ForegroundColor Yellow
Write-Host "Checking each predefined player ID to see which ones have active games:" -ForegroundColor Gray

$activePlayers = @()
foreach ($playerId in $predefinedPlayerIds) {
    Write-Host "Checking player ID: $playerId" -ForegroundColor Gray
    
    try {
        $response = Invoke-RestMethod -Uri "http://localhost:5000/api/player/check-active-game/$playerId" -Method GET
        
        if ($response.hasActiveGame) {
            Write-Host "✅ Player $playerId has active game:" -ForegroundColor Green
            Write-Host "   Game Code: $($response.gameCode)" -ForegroundColor White
            Write-Host "   Game Title: $($response.gameTitle)" -ForegroundColor White
            Write-Host "   Player Name: $($response.player.playerName)" -ForegroundColor White
            Write-Host "   Points: $($response.player.points)" -ForegroundColor White
            
            $activePlayers += @{
                PlayerId = $playerId
                GameCode = $response.gameCode
                PlayerName = $response.player.playerName
                Points = $response.player.points
            }
        } else {
            Write-Host "❌ Player $playerId has no active game" -ForegroundColor Red
        }
    } catch {
        Write-Host "❌ Error checking player $playerId : $($_.Exception.Message)" -ForegroundColor Red
    }
    Write-Host ""
}

# Test 3: Test reconnection for active players
Write-Host "3. Testing reconnection for active players..." -ForegroundColor Yellow
foreach ($activePlayer in $activePlayers) {
    Write-Host "Testing reconnection for player: $($activePlayer.PlayerName) (ID: $($activePlayer.PlayerId))" -ForegroundColor Gray
    
    try {
        $reconnectResponse = Invoke-RestMethod -Uri "http://localhost:5000/api/player/reconnect/$($activePlayer.PlayerId)" -Method GET
        
        if ($reconnectResponse.canReconnect) {
            Write-Host "✅ Player can reconnect:" -ForegroundColor Green
            Write-Host "   Game Code: $($reconnectResponse.gameCode)" -ForegroundColor White
            Write-Host "   Player Name: $($reconnectResponse.player.playerName)" -ForegroundColor White
            Write-Host "   Message: $($reconnectResponse.message)" -ForegroundColor White
        } else {
            Write-Host "❌ Player cannot reconnect: $($reconnectResponse.message)" -ForegroundColor Red
        }
    } catch {
        Write-Host "❌ Error testing reconnection: $($_.Exception.Message)" -ForegroundColor Red
    }
    Write-Host ""
}

# Test 4: Simulate the client-side random selection logic
Write-Host "4. Simulating client-side random selection..." -ForegroundColor Yellow
Write-Host "This simulates what the client does when it randomly selects a player ID:" -ForegroundColor Gray

# Simulate random selection (like the client does)
$randomIndex = Get-Random -Minimum 0 -Maximum $predefinedPlayerIds.Length
$randomPlayerId = $predefinedPlayerIds[$randomIndex]

Write-Host "Randomly selected player ID: $randomPlayerId" -ForegroundColor Cyan

try {
    $response = Invoke-RestMethod -Uri "http://localhost:5000/api/player/check-active-game/$randomPlayerId" -Method GET
    
    if ($response.hasActiveGame) {
        Write-Host "✅ Randomly selected player has active game!" -ForegroundColor Green
        Write-Host "   Game Code: $($response.gameCode)" -ForegroundColor White
        Write-Host "   Player Name: $($response.player.playerName)" -ForegroundColor White
        Write-Host "   This player can rejoin their game!" -ForegroundColor Green
    } else {
        Write-Host "❌ Randomly selected player has no active game" -ForegroundColor Red
        Write-Host "   This player can start a new game" -ForegroundColor Yellow
    }
} catch {
    Write-Host "❌ Error checking random player: $($_.Exception.Message)" -ForegroundColor Red
}

Write-Host ""
Write-Host "=== Test Complete ===" -ForegroundColor Green
Write-Host ""
Write-Host "Expected Behavior:" -ForegroundColor Magenta
Write-Host "✅ Client randomly selects one predefined player ID on app load" -ForegroundColor White
Write-Host "✅ If selected player has active game, show reconnection options" -ForegroundColor White
Write-Host "✅ If selected player has no active game, show normal game creation" -ForegroundColor White
Write-Host "✅ Reconnection uses the selected player ID and existing player name" -ForegroundColor White
Write-Host ""
Write-Host "Client Flow:" -ForegroundColor Magenta
Write-Host "1. App loads → Randomly select one predefined player ID" -ForegroundColor White
Write-Host "2. Check if that player has active game" -ForegroundColor White
Write-Host "3. If yes → Show reconnection UI with player/game details" -ForegroundColor White
Write-Host "4. If no → Show normal game creation UI" -ForegroundColor White
Write-Host "5. User clicks 'Reconnect' → Join game with existing player name" -ForegroundColor White
Write-Host ""
Write-Host "Benefits:" -ForegroundColor Magenta
Write-Host "• Simulates real user behavior (one player at a time)" -ForegroundColor White
Write-Host "• Reduces API calls (only check one player instead of all)" -ForegroundColor White
Write-Host "• Provides seamless reconnection experience" -ForegroundColor White
Write-Host "• Uses predefined player IDs for consistent testing" -ForegroundColor White
