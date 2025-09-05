# Test script to debug reconnection functionality
Write-Host "=== Reconnection Debug Test ===" -ForegroundColor Green
Write-Host ""

# Test 1: Create a game first
Write-Host "1. Creating a test game..." -ForegroundColor Yellow
$createGameBody = @{
    creatorName = "DebugTestPlayer"
    gameName = "Debug Reconnection Test"
    maxPlayers = 4
    isPublic = $true
    categoryIds = @(1, 2, 3)
} | ConvertTo-Json

try {
    $createResponse = Invoke-RestMethod -Uri "http://localhost:5000/api/game/create-with-categories" -Method POST -Body $createGameBody -ContentType "application/json"
    $gameCode = $createResponse.gameCode
    Write-Host "✅ Game created with code: $gameCode" -ForegroundColor Green
    
    # Wait for sync
    Start-Sleep -Seconds 3
    
} catch {
    Write-Host "❌ Error creating test game: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}

# Test 2: Check if we can find the game using predefined player IDs
Write-Host ""
Write-Host "2. Checking predefined player IDs for active games..." -ForegroundColor Yellow

$predefinedPlayerIds = @(
    "4453a3ef-627b-4dcc-aa74-5da11d2c92ad",
    "71bfa1fc-2c10-4996-abc0-86c2a7e4f2e0",
    "c115f4c7-1dbe-4159-9c52-0d8aace8e9d9"
)

$foundActiveGame = $false
foreach ($playerId in $predefinedPlayerIds) {
    Write-Host "Checking player ID: $playerId" -ForegroundColor Gray
    
    try {
        $response = Invoke-RestMethod -Uri "http://localhost:5000/api/player/check-active-game/$playerId" -Method GET
        
        if ($response.hasActiveGame) {
            Write-Host "✅ Found active game for player $playerId:" -ForegroundColor Green
            Write-Host "   Game Code: $($response.gameCode)" -ForegroundColor White
            Write-Host "   Game Title: $($response.gameTitle)" -ForegroundColor White
            Write-Host "   Player Name: $($response.player.playerName)" -ForegroundColor White
            Write-Host "   Points: $($response.player.points)" -ForegroundColor White
            
            $foundActiveGame = $true
            
            # Test reconnection endpoint
            Write-Host "   Testing reconnection endpoint..." -ForegroundColor Gray
            $reconnectResponse = Invoke-RestMethod -Uri "http://localhost:5000/api/player/reconnect/$playerId" -Method GET
            
            if ($reconnectResponse.canReconnect) {
                Write-Host "   ✅ Reconnection endpoint works!" -ForegroundColor Green
                Write-Host "   Game Code: $($reconnectResponse.gameCode)" -ForegroundColor White
                Write-Host "   Player Name: $($reconnectResponse.player.playerName)" -ForegroundColor White
            } else {
                Write-Host "   ❌ Reconnection endpoint failed: $($reconnectResponse.message)" -ForegroundColor Red
            }
            break
        } else {
            Write-Host "❌ No active game for player $playerId" -ForegroundColor Red
        }
    } catch {
        Write-Host "❌ Error checking player $playerId : $($_.Exception.Message)" -ForegroundColor Red
    }
    Write-Host ""
}

if (-not $foundActiveGame) {
    Write-Host "❌ No active games found for any predefined player ID" -ForegroundColor Red
    Write-Host "This might be because:" -ForegroundColor Yellow
    Write-Host "  - The game was created with a different player ID" -ForegroundColor White
    Write-Host "  - The background sync hasn't run yet" -ForegroundColor White
    Write-Host "  - The predefined player IDs aren't being used" -ForegroundColor White
}

Write-Host ""
Write-Host "=== Debug Information ===" -ForegroundColor Magenta
Write-Host "If reconnection button doesn't work, check:" -ForegroundColor White
Write-Host "1. Browser console for JavaScript errors" -ForegroundColor White
Write-Host "2. Network tab for failed API calls" -ForegroundColor White
Write-Host "3. Backend logs for errors" -ForegroundColor White
Write-Host "4. SignalR connection status" -ForegroundColor White
Write-Host ""
Write-Host "Expected client behavior:" -ForegroundColor Magenta
Write-Host "1. App loads → Randomly selects one predefined player ID" -ForegroundColor White
Write-Host "2. Checks if that player has active game" -ForegroundColor White
Write-Host "3. If yes → Shows reconnection UI" -ForegroundColor White
Write-Host "4. User clicks 'Reconnect' → Calls ReconnectToGameAsync" -ForegroundColor White
Write-Host "5. Sets gameCode and playerName → Calls JoinGameDirectly" -ForegroundColor White
Write-Host "6. Calls GameHub.JoinGameAsync → Should join the game" -ForegroundColor White
Write-Host ""
Write-Host "Debug steps:" -ForegroundColor Magenta
Write-Host "1. Open browser developer tools (F12)" -ForegroundColor White
Write-Host "2. Go to Console tab" -ForegroundColor White
Write-Host "3. Click the reconnect button" -ForegroundColor White
Write-Host "4. Look for console.log messages" -ForegroundColor White
Write-Host "5. Check for any error messages" -ForegroundColor White
