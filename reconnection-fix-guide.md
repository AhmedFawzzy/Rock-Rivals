# Player Reconnection Fix - Implementation Guide

## Problem Summary

When a player disconnects and reconnects to an active game, other players in the game don't receive the `PlayerReconnected` event. The disconnected player is completely removed from the game, making seamless reconnection impossible.

### Root Cause

The current implementation removes players completely when they disconnect:
- `OnDisconnectedAsync` → `HandlePlayerDisconnection` → Player is removed from game
- When reconnecting via `OnConnectedAsync`, the player no longer exists in the game
- `PlayerReconnected` event is sent, but player is not actually in the game roster

---

## Solution: Implement Graceful Disconnection Handling

Instead of removing players immediately, mark them as disconnected and allow reconnection within a grace period.

---

## Implementation Steps

### Step 1: Update Player Status Enum (if needed)

Ensure your `PlayerStatus` enum has a `Disconnected` state:

```csharp
public enum PlayerStatus
{
    Waiting = 0,
    Active = 1,
    Disconnected = 2,
    Left = 3
}
```

---

### Step 2: Modify `GameStateService.HandlePlayerDisconnection`

**File:** `Rock_Rivals_BackEnd/Services/GameStateService.cs`

Replace the disconnection logic to preserve players during active games:

```csharp
public async Task HandlePlayerDisconnection(string gameCode, string playerId)
{
    var gameRoom = _storage.GetGameRoom(gameCode);
    if (gameRoom == null) return;

    var player = gameRoom.Players.FirstOrDefault(p => p.Id == playerId);
    if (player == null) return;

    _logger.LogInformation($"Handling disconnection of player {player.Name} in game {gameCode}");

    // Mark disconnection time
    player.LastActivity = DateTime.UtcNow;

    // Handle based on game status
    if (gameRoom.Status == GameStatus.Waiting)
    {
        // In waiting room: Remove player completely
        _logger.LogInformation($"Removing player {player.Name} from waiting room {gameCode}");
        
        gameRoom.Players.Remove(player);
        _storage.RemovePlayer(playerId);
        _storage.UpdateGameRoom(gameRoom);
        
        // Notify other players
        await _hubContext.Clients.Group(gameCode).SendAsync("PlayerLeft", player);
        
        // Sync to database
        await _cacheToDatabaseSyncService.HandleDataChangeAsync(gameCode, "player_left", new
        {
            PlayerId = playerId,
            PlayerName = player.Name,
            Timestamp = DateTime.UtcNow
        });

        _logger.LogInformation($"Player {player.Name} removed from game {gameCode}. Players remaining: {gameRoom.Players.Count}");
        
        // Check if creator left - cancel game
        if (player.IsCreator && gameRoom.Players.Count > 0)
        {
            _logger.LogInformation($"Creator left waiting room {gameCode}, cancelling game");
            await _hubContext.Clients.Group(gameCode).SendAsync("GameCancelled", new
            {
                GameCode = gameCode,
                Reason = "Creator left the game",
                Timestamp = DateTime.UtcNow
            });
            _storage.RemoveGameRoom(gameCode);
        }
    }
    else if (gameRoom.Status == GameStatus.InProgress)
    {
        // In active game: Mark as disconnected, don't remove
        _logger.LogInformation($"Marking player {player.Name} as disconnected in active game {gameCode}");
        
        player.Status = PlayerStatus.Disconnected;
        _storage.UpdatePlayer(player);
        _storage.UpdateGameRoom(gameRoom);
        
        // Notify other players (they see disconnection status)
        await _hubContext.Clients.Group(gameCode).SendAsync("PlayerDisconnected", player);
        
        // Update game room for all clients
        await SendGameRoomUpdate(gameCode);
        
        // Check if this affects current turn
        if (gameRoom.GameState.CurrentPlayerId == playerId)
        {
            _logger.LogInformation($"Current player {player.Name} disconnected, handling turn skip");
            
            // Handle based on current phase
            if (gameRoom.GameState.CurrentPhase == TurnPhase.SelectingQuestion)
            {
                await HandleQuestionSelectionTimeout(gameCode, playerId);
            }
            else if (gameRoom.GameState.CurrentPhase == TurnPhase.AnsweringQuestion)
            {
                await ProcessTimeoutAsIncorrectAnswer(gameCode, playerId);
            }
        }
        
        // Check if all active players are disconnected
        var activePlayers = gameRoom.Players.Where(p => p.Status != PlayerStatus.Disconnected).ToList();
        if (activePlayers.Count == 0)
        {
            _logger.LogInformation($"All players disconnected from game {gameCode}, marking for cleanup");
            // Game will be cleaned up by ConnectionMonitorService
        }
    }
    else if (gameRoom.Status == GameStatus.Ended)
    {
        // Game already ended, just remove the player
        _logger.LogInformation($"Removing player {player.Name} from ended game {gameCode}");
        gameRoom.Players.Remove(player);
        _storage.RemovePlayer(playerId);
        _storage.UpdateGameRoom(gameRoom);
    }
}

private async Task SendGameRoomUpdate(string gameCode)
{
    var gameRoom = _storage.GetGameRoom(gameCode);
    if (gameRoom == null) return;
    
    var gameRoomDto = await MapToGameRoomDto(gameRoom);
    var currentPlayer = gameRoom.Players.FirstOrDefault(p => p.Id == gameRoom.GameState.CurrentPlayerId);
    var categoriesWithQuestions = await GetCategoriesWithQuestions(gameRoom.SelectedCategories, gameCode);
    
    await _hubContext.Clients.Group(gameCode).SendAsync("GameRoomUpdated", new
    {
        GameRoom = gameRoomDto,
        CurrentPlayer = currentPlayer,
        CategoriesWithQuestions = categoriesWithQuestions
    });
}
```

---

### Step 3: Update `GameHub.OnConnectedAsync` for Better Reconnection

**File:** `Rock_Rivals_BackEnd/Hubs/GameHub.cs`

Enhance the reconnection detection:

```csharp
public override async Task OnConnectedAsync()
{
    _logger.LogInformation($"Client connected: {Context.ConnectionId}");
    
    // Try to find existing player by user ID
    var userId = Context.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
    Models.Game.Player? existingPlayer = null;
    
    if (!string.IsNullOrEmpty(userId))
    {
        // Search all players for this user ID
        var allPlayers = _storage.GetAllPlayers();
        existingPlayer = allPlayers.FirstOrDefault(p => 
            p.UserId == userId && 
            !string.IsNullOrEmpty(p.GameRoomId) &&
            p.Status == PlayerStatus.Disconnected);
        
        if (existingPlayer != null)
        {
            _logger.LogInformation($"Found disconnected player {existingPlayer.Name} (ID: {existingPlayer.Id}) in game {existingPlayer.GameRoomId}");
            
            // Update connection and status
            existingPlayer.ConnectionId = Context.ConnectionId;
            existingPlayer.Status = PlayerStatus.Active;
            existingPlayer.LastActivity = DateTime.UtcNow;
            _storage.UpdatePlayer(existingPlayer);
            
            // Rejoin SignalR group
            await Groups.AddToGroupAsync(Context.ConnectionId, existingPlayer.GameRoomId);
            
            // Get game room
            var gameRoom = await _gameService.GetGameStatusAsync(existingPlayer.GameRoomId);
            if (gameRoom != null)
            {
                // Notify all players
                await Clients.Group(existingPlayer.GameRoomId).SendAsync("PlayerReconnected", existingPlayer);
                _logger.LogInformation($"Sent PlayerReconnected event for {existingPlayer.Name} in game {existingPlayer.GameRoomId}");
                
                // Send updated game room to everyone
                var gameRoomDto = await MapToGameRoomDtoAsync(gameRoom);
                var currentPlayer = await _gameService.GetCurrentPlayerAsync(existingPlayer.GameRoomId);
                var categoriesWithQuestions = await GetCategoriesWithQuestionsAsync(gameRoom.SelectedCategories, existingPlayer.GameRoomId);
                
                await Clients.Group(existingPlayer.GameRoomId).SendAsync("GameRoomUpdated", new
                {
                    GameRoom = gameRoomDto,
                    CurrentPlayer = currentPlayer,
                    CategoriesWithQuestions = categoriesWithQuestions
                });
                
                _logger.LogInformation($"Auto-reconnection complete for {existingPlayer.Name}");
            }
        }
    }
    
    await base.OnConnectedAsync();
}
```

---

### Step 4: Add Grace Period Cleanup (Optional but Recommended)

**File:** `Rock_Rivals_BackEnd/Services/ConnectionMonitorService.cs`

Add a method to clean up players disconnected for too long:

```csharp
public class ConnectionMonitorService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ConnectionMonitorService> _logger;
    private const int CHECK_INTERVAL_SECONDS = 30; // Check every 30 seconds
    private const int DISCONNECTED_GRACE_PERIOD_MINUTES = 5; // 5 minute grace period

    // ... existing code ...

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Connection monitor service starting...");
        
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using (var scope = _serviceProvider.CreateScope())
                {
                    var storage = scope.ServiceProvider.GetRequiredService<InMemoryStorage>();
                    var hubContext = scope.ServiceProvider.GetRequiredService<IHubContext<GameHub>>();
                    
                    await CleanupDisconnectedPlayers(storage, hubContext);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in connection monitor service");
            }
            
            await Task.Delay(TimeSpan.FromSeconds(CHECK_INTERVAL_SECONDS), stoppingToken);
        }
    }

    private async Task CleanupDisconnectedPlayers(InMemoryStorage storage, IHubContext<GameHub> hubContext)
    {
        var cutoffTime = DateTime.UtcNow.AddMinutes(-DISCONNECTED_GRACE_PERIOD_MINUTES);
        var allPlayers = storage.GetAllPlayers();
        
        var expiredPlayers = allPlayers.Where(p => 
            p.Status == PlayerStatus.Disconnected &&
            p.LastActivity < cutoffTime &&
            !string.IsNullOrEmpty(p.GameRoomId)).ToList();
        
        foreach (var player in expiredPlayers)
        {
            _logger.LogInformation($"Removing player {player.Name} - disconnected for over {DISCONNECTED_GRACE_PERIOD_MINUTES} minutes");
            
            var gameRoom = storage.GetGameRoom(player.GameRoomId);
            if (gameRoom != null)
            {
                gameRoom.Players.Remove(player);
                storage.UpdateGameRoom(gameRoom);
                
                // Notify remaining players
                await hubContext.Clients.Group(player.GameRoomId).SendAsync("PlayerLeft", player);
                
                _logger.LogInformation($"Player {player.Name} permanently removed from game {player.GameRoomId}");
            }
            
            storage.RemovePlayer(player.Id);
        }
    }
}
```

---

### Step 5: Update Client-Side Reconnection Logic

**File:** `Rock_Rivals_Client/Services/GameHubService.cs`

The client should be ready to handle reconnection, but ensure the `Reconnected` handler calls the server:

```csharp
_hubConnection.Reconnected += async (connectionId) =>
{
    Console.WriteLine($"Connection reconnected: {connectionId}");
    _isReconnecting = false;
    _reconnectAttempts = 0;
    ConnectionStateChanged?.Invoke(true);
    
    // Restart heartbeat timer
    StartHeartbeatTimer();
    
    // Check if we have saved game state
    var hasGameState = await LoadGameStateFromStorage();
    
    if (hasGameState && CurrentPlayer != null && CurrentGameRoom != null)
    {
        Console.WriteLine($"Attempting to rejoin game {CurrentGameRoom.Code} as {CurrentPlayer.Name}");
        
        // The server's OnConnectedAsync should handle reconnection automatically
        // But we can also explicitly rejoin to be safe
        await JoinGameAsync(CurrentGameRoom.Code, CurrentPlayer.Name);
        
        // Clear storage after successful rejoin
        await Task.Delay(1000);
        await ClearGameStateFromStorage();
    }
    else
    {
        // No saved state, check server for active game
        var activeGame = await _reconnectionService.GetCurrentUserReconnectInfoAsync();
        if (activeGame != null && activeGame.CanReconnect)
        {
            Console.WriteLine($"Found active game {activeGame.GameCode} on server, rejoining...");
            await JoinGameAsync(activeGame.GameCode, activeGame.Player.PlayerName);
        }
    }
};
```

---

## Testing Checklist

- [ ] Player disconnects during waiting room → Removed from game
- [ ] Player disconnects during active game → Marked as disconnected, not removed
- [ ] Disconnected player reconnects within 5 minutes → Successfully rejoins
- [ ] Other players see "Player Disconnected" notification
- [ ] Other players see "Player Reconnected" notification
- [ ] Game continues normally if current player disconnects (turn skips)
- [ ] Disconnected player sees game state when reconnecting
- [ ] Player disconnected > 5 minutes → Permanently removed
- [ ] All players disconnect → Game marked for cleanup

---

## Benefits of This Solution

1. **Seamless Reconnection**: Players can rejoin without losing game progress
2. **Better UX**: Other players see real-time connection status
3. **Network Resilience**: Handles temporary connection issues gracefully
4. **Automatic Cleanup**: Permanently removes players after grace period
5. **No Data Loss**: Game state preserved during reconnection

---

## Configuration

You can adjust these values based on your needs:

```csharp
// In ConnectionMonitorService.cs
private const int CHECK_INTERVAL_SECONDS = 30;          // How often to check
private const int DISCONNECTED_GRACE_PERIOD_MINUTES = 5; // How long to wait

// In GameHubService.cs (client)
private const int HEARTBEAT_INTERVAL_SECONDS = 8;        // Keep-alive frequency
```

---

## Additional Recommendations

### 1. Add Disconnection Visual Indicator

Show disconnected players in a different style:

```csharp
// In your UI component
@foreach (var player in GameRoom.Players)
{
    <div class="player-card @(player.Status == PlayerStatus.Disconnected ? "disconnected" : "")">
        @if (player.Status == PlayerStatus.Disconnected)
        {
            <span class="status-icon">🔌</span>
        }
        <span>@player.Name</span>
        <span>@player.Score pts</span>
    </div>
}
```

### 2. Add Reconnection Toast Notification

```csharp
// In your GameHubService event handler
_hubConnection.On<Player>("PlayerReconnected", (player) =>
{
    Console.WriteLine($"Player {player.Name} reconnected");
    ShowToast($"🟢 {player.Name} reconnected to the game");
    PlayerReconnected?.Invoke(player);
});
```

### 3. Log Reconnection Events

Add logging to track reconnection metrics:

```csharp
await _gameStateLogger.LogPlayerReconnectedAsync(gameRoom, player);
```

---

## Troubleshooting

**Problem**: Player still gets removed on disconnect  
**Solution**: Check that `HandlePlayerDisconnection` properly checks game status

**Problem**: PlayerReconnected event not firing  
**Solution**: Verify player is being found in `OnConnectedAsync` by user ID

**Problem**: Client doesn't save game state  
**Solution**: Check browser console for localStorage errors

**Problem**: Multiple reconnection attempts  
**Solution**: Add reconnection debouncing in client code

---

## Summary

This solution transforms player disconnection from a destructive event into a temporary status change, allowing for graceful reconnection and better overall user experience. The implementation preserves game state, notifies all players appropriately, and automatically cleans up after a grace period.