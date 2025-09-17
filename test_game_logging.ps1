# Test script for Game State JSON Logging functionality
# This script tests the game logging endpoints and demonstrates the logging features

$baseUrl = "https://localhost:7001"
$apiUrl = "$baseUrl/api/GameLogs"

Write-Host "=== Testing Game State JSON Logging ===" -ForegroundColor Green
Write-Host ""

# Function to get authorization header (you'll need a valid JWT token)
function Get-AuthHeaders {
    # Replace with actual JWT token for testing
    $token = "your_jwt_token_here"
    return @{
        "Authorization" = "Bearer $token"
        "Content-Type" = "application/json"
    }
}

# Test 1: Get recent logs across all games
Write-Host "Test 1: Get Recent Logs (Last 10 events)" -ForegroundColor Yellow
try {
    $headers = Get-AuthHeaders
    $response = Invoke-RestMethod -Uri "$apiUrl/recent?count=10" -Method GET -Headers $headers -ErrorAction Stop
    
    Write-Host "Success! Retrieved $($response.Count) recent log events" -ForegroundColor Green
    
    if ($response.Count -gt 0) {
        Write-Host "Sample log events:" -ForegroundColor Cyan
        foreach ($log in $response | Select-Object -First 3) {
            Write-Host "  Event: $($log.eventType) | Game: $($log.gameCode) | Time: $($log.timestamp)" -ForegroundColor Gray
        }
    } else {
        Write-Host "No log events found. Create and play some games to generate logs!" -ForegroundColor Yellow
    }
}
catch {
    Write-Host "Error (expected if no auth token): $($_.Exception.Message)" -ForegroundColor Red
    Write-Host "This endpoint requires authentication" -ForegroundColor Gray
}

Write-Host ""

# Test 2: Get logs for a specific game (example game code)
Write-Host "Test 2: Get Logs for Specific Game" -ForegroundColor Yellow
$testGameCode = "ABC123"
try {
    $headers = Get-AuthHeaders
    $response = Invoke-RestMethod -Uri "$apiUrl/game/$testGameCode" -Method GET -Headers $headers -ErrorAction Stop
    
    Write-Host "Success! Retrieved $($response.Count) log events for game $testGameCode" -ForegroundColor Green
    
    if ($response.Count -gt 0) {
        Write-Host "Game lifecycle events:" -ForegroundColor Cyan
        foreach ($log in $response) {
            Write-Host "  $($log.timestamp): $($log.eventType)" -ForegroundColor Gray
        }
    }
}
catch {
    Write-Host "Error: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host "Game $testGameCode may not exist or have logs" -ForegroundColor Gray
}

Write-Host ""

# Test 3: Get logs by event type
Write-Host "Test 3: Get Logs by Event Type (GameCreated)" -ForegroundColor Yellow
try {
    $headers = Get-AuthHeaders
    $response = Invoke-RestMethod -Uri "$apiUrl/events/GameCreated?count=5" -Method GET -Headers $headers -ErrorAction Stop
    
    Write-Host "Success! Retrieved $($response.Count) GameCreated events" -ForegroundColor Green
    
    foreach ($log in $response) {
        Write-Host "  Game $($log.gameCode) created at $($log.timestamp)" -ForegroundColor Gray
    }
}
catch {
    Write-Host "Error: $($_.Exception.Message)" -ForegroundColor Red
}

Write-Host ""

# Test 4: Get game statistics
Write-Host "Test 4: Get Overall Logging Statistics" -ForegroundColor Yellow
try {
    $headers = Get-AuthHeaders
    $response = Invoke-RestMethod -Uri "$apiUrl/stats" -Method GET -Headers $headers -ErrorAction Stop
    
    Write-Host "Logging Statistics:" -ForegroundColor Green
    Write-Host "  Total Recent Events: $($response.totalRecentEvents)" -ForegroundColor Cyan
    Write-Host "  Unique Games: $($response.uniqueGames)" -ForegroundColor Cyan
    Write-Host "  Last Hour Events: $($response.lastHourEvents)" -ForegroundColor Cyan
    Write-Host "  Last 24 Hour Events: $($response.last24HourEvents)" -ForegroundColor Cyan
    
    if ($response.eventTypes) {
        Write-Host "  Top Event Types:" -ForegroundColor Cyan
        foreach ($eventType in $response.eventTypes | Select-Object -First 5) {
            Write-Host "    $($eventType.eventType): $($eventType.count)" -ForegroundColor Gray
        }
    }
}
catch {
    Write-Host "Error: $($_.Exception.Message)" -ForegroundColor Red
}

Write-Host ""

# Test 5: Test log file structure
Write-Host "Test 5: Check Log File Structure" -ForegroundColor Yellow
$logsDir = "logs/game-states"

if (Test-Path $logsDir) {
    Write-Host "Logs directory exists: $logsDir" -ForegroundColor Green
    
    $logFiles = Get-ChildItem -Path $logsDir -Filter "*.json" | Sort-Object LastWriteTime -Descending | Select-Object -First 5
    
    if ($logFiles.Count -gt 0) {
        Write-Host "Recent log files:" -ForegroundColor Cyan
        foreach ($file in $logFiles) {
            $fileSize = [math]::Round($file.Length / 1KB, 2)
            Write-Host "  $($file.Name) - $fileSize KB - $($file.LastWriteTime)" -ForegroundColor Gray
        }
        
        # Show sample log entries from the most recent file
        $latestFile = $logFiles[0]
        Write-Host "Sample entries from $($latestFile.Name):" -ForegroundColor Cyan
        
        $lines = Get-Content -Path $latestFile.FullName | Select-Object -First 3
        foreach ($line in $lines) {
            if ($line.Trim()) {
                try {
                    $logEntry = $line | ConvertFrom-Json
                    Write-Host "  $($logEntry.timestamp): $($logEntry.eventType) - Game: $($logEntry.gameCode)" -ForegroundColor Gray
                }
                catch {
                    Write-Host "  Raw line: $($line.Substring(0, [Math]::Min(80, $line.Length)))..." -ForegroundColor Gray
                }
            }
        }
    } else {
        Write-Host "No log files found. Start some games to generate logs!" -ForegroundColor Yellow
    }
} else {
    Write-Host "Logs directory not found. Will be created when games are played." -ForegroundColor Yellow
}

Write-Host ""

# Test 6: Create a sample log entry (if authenticated)
Write-Host "Test 6: Create Custom Log Entry" -ForegroundColor Yellow
try {
    $headers = Get-AuthHeaders
    $customLogData = @{
        gameCode = "TEST123"
        eventType = "TestEvent"
        eventData = @{
            testProperty = "testValue"
            timestamp = (Get-Date).ToString("o")
        }
        metadata = @{
            source = "PowerShellTest"
            version = "1.0"
        }
    } | ConvertTo-Json -Depth 3

    $response = Invoke-RestMethod -Uri "$apiUrl/custom" -Method POST -Body $customLogData -Headers $headers -ErrorAction Stop
    Write-Host "Success! Custom log entry created" -ForegroundColor Green
}
catch {
    Write-Host "Error: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host "Custom logging requires authentication" -ForegroundColor Gray
}

Write-Host ""
Write-Host "=== Game State Logging Tests Complete ===" -ForegroundColor Green
Write-Host ""
Write-Host "JSON Log Features:" -ForegroundColor Cyan
Write-Host "✓ Comprehensive game event logging" -ForegroundColor Green
Write-Host "✓ Structured JSON format with rich metadata" -ForegroundColor Green
Write-Host "✓ Real-time logging during gameplay" -ForegroundColor Green
Write-Host "✓ RESTful API for log retrieval and analysis" -ForegroundColor Green
Write-Host "✓ File-based storage with daily rotation" -ForegroundColor Green
Write-Host "✓ Event filtering and search capabilities" -ForegroundColor Green
Write-Host "✓ Game statistics and analytics" -ForegroundColor Green
Write-Host "✓ Export functionality for external analysis" -ForegroundColor Green
Write-Host ""
Write-Host "Log File Location: logs/game-states/" -ForegroundColor Yellow
Write-Host "File Format: game_{gameCode}_{date}.json" -ForegroundColor Yellow
Write-Host "Authentication: Required for most endpoints" -ForegroundColor Yellow
