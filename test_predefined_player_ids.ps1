# Test script to verify predefined player IDs are being used
Write-Host "=== Predefined Player IDs Test ===" -ForegroundColor Green
Write-Host ""

# Expected predefined IDs
$expectedIds = @(
    "4453a3ef-627b-4dcc-aa74-5da11d2c92ad",
    "71bfa1fc-2c10-4996-abc0-86c2a7e4f2e0",
    "c115f4c7-1dbe-4159-9c52-0d8aace8e9d9"
)

Write-Host "Expected Player IDs:" -ForegroundColor Cyan
foreach ($id in $expectedIds) {
    Write-Host "  - $id" -ForegroundColor White
}
Write-Host ""

# Test 1: Create a game
Write-Host "1. Creating a game..." -ForegroundColor Yellow
$createGameBody = @{
    creatorName = "TestCreator"
    gameName = "Predefined IDs Test"
    maxPlayers = 4
    isPublic = $true
    categoryIds = @(1, 2, 3)
} | ConvertTo-Json

try {
    $createResponse = Invoke-RestMethod -Uri "http://localhost:5000/api/game/create-with-categories" -Method POST -Body $createGameBody -ContentType "application/json"
    $gameCode = $createResponse.gameCode
    Write-Host "✅ Game created with code: $gameCode" -ForegroundColor Green
    
    # Check if creator got the first predefined ID
    $creatorId = $createResponse.creator.id
    Write-Host "Creator ID: $creatorId" -ForegroundColor Cyan
    if ($creatorId -eq $expectedIds[0]) {
        Write-Host "✅ Creator got first predefined ID" -ForegroundColor Green
    } else {
        Write-Host "❌ Creator did not get expected ID. Expected: $($expectedIds[0]), Got: $creatorId" -ForegroundColor Red
    }
} catch {
    Write-Host "❌ Error creating game: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}

Write-Host ""

# Test 2: Join players and check their IDs
Write-Host "2. Joining players and checking IDs..." -ForegroundColor Yellow
$playerNames = @("Player1", "Player2")
$actualPlayerIds = @($creatorId) # Start with creator ID

foreach ($playerName in $playerNames) {
    $joinGameBody = @{
        gameCode = $gameCode
        playerName = $playerName
    } | ConvertTo-Json

    try {
        $joinResponse = Invoke-RestMethod -Uri "http://localhost:5000/api/game/join" -Method POST -Body $joinGameBody -ContentType "application/json"
        $playerId = $joinResponse.player.id
        $actualPlayerIds += $playerId
        Write-Host "✅ $playerName joined with ID: $playerId" -ForegroundColor Green
    } catch {
        Write-Host "❌ Error joining $playerName : $($_.Exception.Message)" -ForegroundColor Red
    }
}

Write-Host ""

# Test 3: Verify all IDs are from predefined list
Write-Host "3. Verifying all player IDs are from predefined list..." -ForegroundColor Yellow
$allIdsValid = $true

for ($i = 0; $i -lt $actualPlayerIds.Count; $i++) {
    $actualId = $actualPlayerIds[$i]
    $expectedId = $expectedIds[$i % $expectedIds.Count]
    
    if ($actualId -eq $expectedId) {
        Write-Host "✅ Player $($i + 1) has correct ID: $actualId" -ForegroundColor Green
    } else {
        Write-Host "❌ Player $($i + 1) has incorrect ID. Expected: $expectedId, Got: $actualId" -ForegroundColor Red
        $allIdsValid = $false
    }
}

Write-Host ""

# Test 4: Check if IDs rotate correctly (test with more players)
Write-Host "4. Testing ID rotation with additional players..." -ForegroundColor Yellow
$additionalPlayers = @("Player3", "Player4", "Player5")

foreach ($playerName in $additionalPlayers) {
    $joinGameBody = @{
        gameCode = $gameCode
        playerName = $playerName
    } | ConvertTo-Json

    try {
        $joinResponse = Invoke-RestMethod -Uri "http://localhost:5000/api/game/join" -Method POST -Body $joinGameBody -ContentType "application/json"
        $playerId = $joinResponse.player.id
        $expectedId = $expectedIds[($actualPlayerIds.Count) % $expectedIds.Count]
        
        Write-Host "Player $($actualPlayerIds.Count + 1) ($playerName): $playerId" -ForegroundColor Cyan
        Write-Host "Expected: $expectedId" -ForegroundColor Gray
        
        if ($playerId -eq $expectedId) {
            Write-Host "✅ ID rotation working correctly" -ForegroundColor Green
        } else {
            Write-Host "❌ ID rotation not working. Expected: $expectedId, Got: $playerId" -ForegroundColor Red
        }
        
        $actualPlayerIds += $playerId
    } catch {
        Write-Host "❌ Error joining $playerName : $($_.Exception.Message)" -ForegroundColor Red
    }
}

Write-Host ""

# Test 5: Check database sync with predefined IDs
Write-Host "5. Checking database sync with predefined IDs..." -ForegroundColor Yellow
Write-Host "Waiting 3 seconds for background sync..." -ForegroundColor Gray
Start-Sleep -Seconds 3

try {
    $syncStatus = Invoke-RestMethod -Uri "http://localhost:5000/api/sync/status/$gameCode" -Method GET
    Write-Host "Sync Status:" -ForegroundColor Cyan
    $syncStatus | ConvertTo-Json -Depth 3
} catch {
    Write-Host "❌ Error getting sync status: $($_.Exception.Message)" -ForegroundColor Red
}

Write-Host ""
Write-Host "=== Test Summary ===" -ForegroundColor Green
Write-Host ""

if ($allIdsValid) {
    Write-Host "✅ All player IDs are using predefined values" -ForegroundColor Green
} else {
    Write-Host "❌ Some player IDs are not using predefined values" -ForegroundColor Red
}

Write-Host ""
Write-Host "Expected Behavior:" -ForegroundColor Magenta
Write-Host "• Creator gets first predefined ID: $($expectedIds[0])" -ForegroundColor White
Write-Host "• Players get IDs in rotation: $($expectedIds[1]), $($expectedIds[2]), $($expectedIds[0]), ..." -ForegroundColor White
Write-Host "• IDs cycle through the predefined list when more than 3 players join" -ForegroundColor White
Write-Host "• Database sync works with these predefined IDs" -ForegroundColor White
Write-Host ""
Write-Host "Benefits:" -ForegroundColor Magenta
Write-Host "• Consistent player IDs for testing and debugging" -ForegroundColor White
Write-Host "• Easier to track players in database logs" -ForegroundColor White
Write-Host "• Predictable ID assignment for automated testing" -ForegroundColor White
Write-Host "• No random GUID generation" -ForegroundColor White
