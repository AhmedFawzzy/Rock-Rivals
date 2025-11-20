# Skip Disconnected Player Turn - Implementation Guide

## Problem Summary

When a player is disconnected and it becomes their turn to select a question or answer, the game gets stuck waiting for a disconnected player to act. The game should automatically skip disconnected players and move to the next active player.

### Current Behavior

1. Player disconnects and is marked with `PlayerStatus.Disconnected`
2. Game advances turns normally
3. When it's the disconnected player's turn, game waits indefinitely
4. No timeout or skip mechanism for disconnected players

### Desired Behavior

1. When advancing turns, skip any disconnected players
2. Find the next active (non-disconnected) player
3. If all players are disconnected, end the game
4. Handle both question selection phase and answering phase

---

## Solution Overview

We need to modify the turn advancement logic in two places:

1. **`GameStateService.StartNewTurn`** - Skip disconnected players when starting a new turn
2. **`GameService.AdvanceTurnAsync`** - Update the core turn advancement logic to skip disconnected players

---

## Implementation Steps

### Step 1: Update `GameService.AdvanceTurnAsync`

**File:** `Rock_Rivals_BackEnd/Services/GameService.cs`

Modify the turn advancement to skip disconnected players:

```csharp
public async Task<bool> AdvanceTurnAsync(string gameCode)
{
    var gameRoom = _storage.GetGameRoom(gameCode);
    if (gameRoom == null)
    {
        return false;
    }

    // Get all active (non-disconnected) players
    var activePlayers = gameRoom.Players
        .Where(p => p.Status != PlayerStatus.Disconnected)
        .OrderBy(p => p.JoinOrder)
        .ToList();

    if (activePlayers.Count == 0)
    {
        _logger.LogWarning($"AdvanceTurnAsync: No active players in game {gameCode}, cannot advance turn");
        // All players disconnected - game should end
        return false;
    }

    // Find current player's index among active players
    var currentPlayerIndex = activePlayers.FindIndex(p => p.Id == gameRoom.GameState.CurrentPlayerId);
    
    if (currentPlayerIndex == -1)
    {
        // Current player not found in active players (might be disconnected)
        // Start from the first active player
        _logger.LogInformation($"AdvanceTurnAsync: Current player not in active list, starting from first active player");
        gameRoom.GameState.CurrentPlayerId = activePlayers[0].Id;
    }
    else
    {
        // Move to next active player
        var nextPlayerIndex = (currentPlayerIndex + 1) % activePlayers.Count;
        gameRoom.GameState.CurrentPlayerId = activePlayers[nextPlayerIndex].Id;
    }

    gameRoom.CurrentTurn++;
    _storage.UpdateGameRoom(gameRoom);

    _logger.LogInformation($"Advanced turn to player {gameRoom.GameState.CurrentPlayerId} in game {gameCode}");
    return true;
}
```

---

### Step 2: Add Validation in `StartNewTurn`

**File:** `Rock_Rivals_BackEnd/Services/GameStateService.cs`

Add a check to ensure we don't try to start a turn with no active players:

```csharp
public async Task<bool> StartNewTurn(string gameCode)
{
    var gameRoom = _storage.GetGameRoom(gameCode);
    if (gameRoom == null || gameRoom.Status != GameStatus.InProgress)
    {
        return false;
    }

    // Check if game should end (all questions used up)
    var gameEnded = await CheckAndHandleGameEnd(gameCode);
    if (gameEnded)
    {
        return false; // Game end event already sent
    }

    // Check if there are any active players
    var activePlayers = gameRoom.Players
        .Where(p => p.Status != PlayerStatus.Disconnected)
        .ToList();

    if (activePlayers.Count == 0)
    {
        _logger.LogWarning($"StartNewTurn: No active players in game {gameCode}, ending game");
        await HandleGameEnd(gameCode);
        return false;
    }

    // Notify clients to cancel all timers
    await _hubContext.Clients.Group(gameCode).SendAsync("AllTimersCancelled");

    // Advance to next player (this will automatically skip disconnected players)
    await _gameService.AdvanceTurnAsync(gameCode);
    var updatedGameRoom = _storage.GetGameRoom(gameCode);
    var currentPlayer = await _gameService.GetCurrentPlayerAsync(gameCode);

    if (currentPlayer == null)
    {
        _logger.LogWarning($"StartNewTurn: Could not find current player after advancing turn in game {gameCode}");
        return false;
    }

    // Verify the current player is not disconnected (should never happen after AdvanceTurnAsync)
    if (currentPlayer.Status == PlayerStatus.Disconnected)
    {
        _logger.LogError($"StartNewTurn: Current player {currentPlayer.Name} is disconnected after turn advancement in game {gameCode}");
        // Try advancing one more time
        await _gameService.AdvanceTurnAsync(gameCode);
        currentPlayer = await _gameService.GetCurrentPlayerAsync(gameCode);
        
        if (currentPlayer == null || currentPlayer.Status == PlayerStatus.Disconnected)
        {
            _logger.LogError($"StartNewTurn: Still cannot find active player, ending game {gameCode}");
            await HandleGameEnd(gameCode);
            return false;
        }
    }

    // Transition to question selection phase using database state ID
    var selectingQuestionStateId = _gameStateMapping.GetSelectingQuestionStateId();
    updatedGameRoom!.GameState.CurrentGameStateId = selectingQuestionStateId;
    updatedGameRoom.GameState.CurrentPhase = TurnPhase.SelectingQuestion;
    updatedGameRoom.GameState.CurrentQuestionId = null;
    updatedGameRoom.GameState.PlayersAnswered.Clear();
    updatedGameRoom.GameState.PlayerAnswers.Clear();
    updatedGameRoom.GameState.TurnStartTime = DateTime.UtcNow;
    _storage.UpdateGameRoom(updatedGameRoom);
    
    // Update database state
    _ = Task.Run(async () => await UpdateGameStateInDatabaseAsync(gameCode, selectingQuestionStateId));

    // Notify all players about the new turn
    await _hubContext.Clients.Group(gameCode).SendAsync("TurnStarted", new
    {
        CurrentPlayerId = currentPlayer.Id,
        CurrentPlayerName = currentPlayer.Name,
        TimeLimit = QuestionSelectionDuration,
        Duration = QuestionSelectionDuration,
        Phase = "SelectingQuestion",
        PlayerContinues = false
    });

    _logger.LogInformation($"Started new turn for player {currentPlayer.Name} in game {gameCode}");
    return true;
}
```

---

### Step 3: Update `GetNextPlayerToAnswer` to Skip Disconnected Players

**File:** `Rock_Rivals_BackEnd/Services/GameStateService.cs`

This method is already filtering by disconnected status, but let's make it more robust:

```csharp
private Models.Game.Player? GetNextPlayerToAnswer(Models.Game.GameRoom gameRoom)
{
    // Get only active (non-disconnected) players
    var activePlayers = gameRoom.Players
        .Where(p => p.Status != PlayerStatus.Disconnected)
        .OrderBy(p => p.JoinOrder)
        .ToList();

    if (activePlayers.Count == 0)
    {
        _logger.LogWarning($"GetNextPlayerToAnswer: No active players in game {gameRoom.Code}");
        return null;
    }

    var lastAnsweredPlayer = gameRoom.GameState.PlayersAnswered.LastOrDefault();
    if (lastAnsweredPlayer == null)
    {
        _logger.LogWarning($"GetNextPlayerToAnswer: No players have answered yet in game {gameRoom.Code}");
        return null;
    }

    var lastAnsweredIndex = activePlayers.FindIndex(p => p.Id == lastAnsweredPlayer);
    if (lastAnsweredIndex == -1)
    {
        _logger.LogWarning($"GetNextPlayerToAnswer: Last answered player {lastAnsweredPlayer} not found in active players");
        // Start from the first active player
        var firstAvailable = activePlayers.FirstOrDefault(p => !gameRoom.GameState.PlayersAnswered.Contains(p.Id));
        return firstAvailable;
    }

    _logger.LogInformation($"GetNextPlayerToAnswer: Last answered at index {lastAnsweredIndex}, checking {activePlayers.Count} active players");

    // Find next player who hasn't answered yet
    for (int i = 1; i <= activePlayers.Count; i++)
    {
        var nextIndex = (lastAnsweredIndex + i) % activePlayers.Count;
        var nextPlayer = activePlayers[nextIndex];
        
        if (!gameRoom.GameState.PlayersAnswered.Contains(nextPlayer.Id))
        {
            _logger.LogInformation($"GetNextPlayerToAnswer: Found next player {nextPlayer.Name} (ID: {nextPlayer.Id}) at index {nextIndex}");
            return nextPlayer;
        }
    }

    _logger.LogWarning($"GetNextPlayerToAnswer: No available next player found, all active players have answered");
    return null; // All active players have answered
}
```

---

### Step 4: Update `GetNextAvailablePlayerToAnswer`

**File:** `Rock_Rivals_BackEnd/Services/GameStateService.cs`

Make sure this helper method also properly skips disconnected players:

```csharp
private Models.Game.Player? GetNextAvailablePlayerToAnswer(Models.Game.GameRoom gameRoom, string currentPlayerId)
{
    // Get only active (non-disconnected) players
    var orderedPlayers = gameRoom.Players
        .Where(p => p.Status != PlayerStatus.Disconnected)
        .OrderBy(p => p.JoinOrder)
        .ToList();

    if (orderedPlayers.Count == 0)
    {
        _logger.LogWarning($"GetNextAvailablePlayerToAnswer: No active players in game {gameRoom.Code}");
        return null;
    }

    int startIndex = orderedPlayers.FindIndex(p => p.Id == currentPlayerId);
    if (startIndex < 0)
    {
        _logger.LogWarning($"GetNextAvailablePlayerToAnswer: Current player {currentPlayerId} not found in active players");
        // Start from beginning
        startIndex = -1;
    }

    // Look for next player who hasn't answered
    for (int step = 1; step <= orderedPlayers.Count; step++)
    {
        int idx = (startIndex + step) % orderedPlayers.Count;
        var candidate = orderedPlayers[idx];
        
        if (!gameRoom.GameState.PlayersAnswered.Contains(candidate.Id))
        {
            _logger.LogInformation($"GetNextAvailablePlayerToAnswer: Found {candidate.Name} (ID: {candidate.Id})");
            return candidate;
        }
    }

    _logger.LogInformation($"GetNextAvailablePlayerToAnswer: All active players have answered");
    return null; // All active players have answered
}
```

---

### Step 5: Update `MoveToNextPlayerOrEndQuestion`

**File:** `Rock_Rivals_BackEnd/Services/GameStateService.cs`

Ensure this method also considers only active players:

```csharp
private async Task MoveToNextPlayerOrEndQuestion(string gameCode)
{
    var gameRoom = _storage.GetGameRoom(gameCode);
    if (gameRoom == null)
    {
        return;
    }

    // Get only active (non-disconnected) players
    var activePlayers = gameRoom.Players
        .Where(p => p.Status != PlayerStatus.Disconnected)
        .ToList();
    
    var answeredCount = gameRoom.GameState.PlayersAnswered.Count;

    _logger.LogInformation($"MoveToNextPlayerOrEndQuestion: {answeredCount} answered, {activePlayers.Count} active players");

    if (answeredCount >= activePlayers.Count)
    {
        // All active players have answered, end the question
        _logger.LogInformation($"All active players answered, ending question in game {gameCode}");
        await EndQuestion(gameCode, false);
    }
    else
    {
        // Move to next active player
        var nextPlayer = GetNextPlayerToAnswer(gameRoom);
        if (nextPlayer != null)
        {
            _logger.LogInformation($"Moving to next player {nextPlayer.Name} (ID: {nextPlayer.Id}) in game {gameCode}");
            
            // Ensure we're still in the answering phase state
            var answeringQuestionStateId = _gameStateMapping.GetAnsweringQuestionStateId();
            gameRoom.GameState.CurrentGameStateId = answeringQuestionStateId;
            gameRoom.GameState.CurrentPhase = TurnPhase.AnsweringQuestion;
            
            // Update database state
            _ = Task.Run(async () => await UpdateGameStateInDatabaseAsync(gameCode, answeringQuestionStateId));
            
            // Update QuestionStartTime to track when this player's answer turn starts
            gameRoom.GameState.QuestionStartTime = DateTime.UtcNow;
            gameRoom.GameState.CurrentPlayerId = nextPlayer.Id;
            _storage.UpdateGameRoom(gameRoom);

            _logger.LogInformation($"Updated game state - CurrentPlayerId: {nextPlayer.Id}");

            // Notify that it's the next player's turn with duration
            await _hubContext.Clients.Group(gameCode).SendAsync("NextPlayerTurn", new
            {
                PlayerId = nextPlayer.Id,
                PlayerName = nextPlayer.Name,
                TimeLimit = AnswerPhaseDuration,
                Duration = AnswerPhaseDuration
            });
            
            _logger.LogInformation($"Sent NextPlayerTurn event for player {nextPlayer.Name} in game {gameCode}");

            // Give the next player time to read the question before starting the timer
            await Task.Delay(ReadingTimeDuration * 1000);

            // Update QuestionStartTime after reading time
            gameRoom = _storage.GetGameRoom(gameCode);
            if (gameRoom != null && gameRoom.GameState.CurrentPlayerId == nextPlayer.Id)
            {
                gameRoom.GameState.QuestionStartTime = DateTime.UtcNow;
                _storage.UpdateGameRoom(gameRoom);
            }
        }
        else
        {
            // No more active players available, end question
            _logger.LogInformation($"No more active players available, ending question in game {gameCode}");
            await EndQuestion(gameCode, false);
        }
    }
}
```

---

### Step 6: Add End Game Check for All Disconnected Players

**File:** `Rock_Rivals_BackEnd/Services/GameStateService.cs`

Add a helper method to check if all players are disconnected:

```csharp
/// <summary>
/// Checks if all players in a game are disconnected and ends the game if so.
/// </summary>
private async Task<bool> CheckAndHandleAllPlayersDisconnected(string gameCode)
{
    var gameRoom = _storage.GetGameRoom(gameCode);
    if (gameRoom == null || gameRoom.Status != GameStatus.InProgress)
    {
        return false;
    }

    var activePlayers = gameRoom.Players
        .Where(p => p.Status != PlayerStatus.Disconnected)
        .ToList();

    if (activePlayers.Count == 0)
    {
        _logger.LogInformation($"All players disconnected from game {gameCode}, ending game");
        
        // End the game with a special message
        await HandleGameEndDueToDisconnections(gameCode);
        return true;
    }

    return false;
}

/// <summary>
/// Ends the game when all players have disconnected.
/// </summary>
private async Task HandleGameEndDueToDisconnections(string gameCode)
{
    var gameRoom = _storage.GetGameRoom(gameCode);
    if (gameRoom == null)
    {
        return;
    }

    _logger.LogInformation($"Ending game {gameCode} due to all players disconnecting");

    // Notify clients to cancel all timers
    await _hubContext.Clients.Group(gameCode).SendAsync("AllTimersCancelled");

    // Update game status to ended
    gameRoom.Status = GameStatus.Ended;
    _storage.UpdateGameRoom(gameRoom);
    
    // Trigger sync for game state change
    if (_syncService != null)
    {
        _ = Task.Run(async () => await _syncService.HandleDataChangeAsync(gameCode, "game_status_changed"));
    }

    // Create game end results showing all players as disconnected
    var gameEndResults = new
    {
        GameCode = gameCode,
        GameName = gameRoom.Name,
        EndReason = "All players disconnected",
        FinalScores = gameRoom.Players
            .OrderByDescending(p => p.Score)
            .ThenBy(p => p.JoinOrder)
            .Select((p, index) => new
            {
                Rank = index + 1,
                PlayerId = p.Id,
                PlayerName = p.Name,
                Score = p.Score,
                IsCreator = p.IsCreator,
                Status = "Disconnected"
            })
            .ToList(),
        TotalQuestions = gameRoom.UsedQuestionIds.Count,
        GameDuration = DateTime.UtcNow - gameRoom.CreatedAt,
        EndedAt = DateTime.UtcNow
    };

    // Send game end event (if any clients are still connected)
    await _hubContext.Clients.Group(gameCode).SendAsync("GameEnded", gameEndResults);

    _logger.LogInformation($"Game {gameCode} ended due to all players disconnecting");
}
```

Call this method in `StartNewTurn` before advancing:

```csharp
public async Task<bool> StartNewTurn(string gameCode)
{
    var gameRoom = _storage.GetGameRoom(gameCode);
    if (gameRoom == null || gameRoom.Status != GameStatus.InProgress)
    {
        return false;
    }

    // Check if all players are disconnected
    var allDisconnected = await CheckAndHandleAllPlayersDisconnected(gameCode);
    if (allDisconnected)
    {
        return false;
    }

    // ... rest of the method
}
```

---

## Testing Checklist

### Question Selection Phase
- [ ] Player 1's turn → Player 1 disconnects → Turn advances to Player 2
- [ ] Player 1's turn → Player 2 disconnects → Player 1 continues (unaffected)
- [ ] Player 1 disconnects → Their turn comes up → Automatically skipped to Player 2
- [ ] Only 2 players → Player 1 disconnects on their turn → Advances to Player 2

### Answering Phase
- [ ] Player 1 selecting → Player 2 disconnects → Player 1 selects question → Only active players answer
- [ ] During answering → Current answering player disconnects → Moves to next active player
- [ ] All but one player disconnect during answering → Last player answers alone → Turn advances normally

### Edge Cases
- [ ] All players disconnect → Game ends gracefully
- [ ] Last active player disconnects → Game ends
- [ ] Player disconnects then reconnects → Joins back into active rotation
- [ ] Disconnected player's grace period expires → Permanently removed → Turn continues normally

---

## Client-Side UI Enhancements

### Visual Indicators for Disconnected Players

Update your player list component to show disconnected status:

```razor
@foreach (var player in GameRoom.Players)
{
    <div class="player-card @GetPlayerStatusClass(player)">
        @if (player.Status == PlayerStatus.Disconnected)
        {
            <span class="status-badge disconnected">
                <i class="fas fa-plug"></i> Disconnected
            </span>
        }
        else if (player.Id == CurrentPlayerId)
        {
            <span class="status-badge active">
                <i class="fas fa-star"></i> Current Turn
            </span>
        }
        
        <span class="player-name">@player.Name</span>
        <span class="player-score">@player.Score pts</span>
    </div>
}

@code {
    private string GetPlayerStatusClass(Player player)
    {
        return player.Status switch
        {
            PlayerStatus.Disconnected => "player-disconnected",
            PlayerStatus.Active => player.Id == CurrentPlayerId ? "player-active-turn" : "player-active",
            _ => "player-inactive"
        };
    }
}
```

### CSS Styling

```css
.player-disconnected {
    opacity: 0.5;
    background-color: #f5f5f5;
    border: 2px dashed #ccc;
}

.status-badge {
    display: inline-flex;
    align-items: center;
    gap: 4px;
    padding: 4px 8px;
    border-radius: 12px;
    font-size: 0.75rem;
    font-weight: 600;
}

.status-badge.disconnected {
    background-color: #ff4444;
    color: white;
}

.status-badge.active {
    background-color: #4CAF50;
    color: white;
}
```

---

## Logging Enhancements

Add comprehensive logging to track disconnected player handling:

```csharp
// In AdvanceTurnAsync
_logger.LogInformation($"Turn advancement in game {gameCode}: " +
    $"Active players: {activePlayers.Count}, " +
    $"Total players: {gameRoom.Players.Count}, " +
    $"Current player: {gameRoom.GameState.CurrentPlayerId}");

// In StartNewTurn
_logger.LogInformation($"Starting new turn in game {gameCode}: " +
    $"New current player: {currentPlayer.Name} (ID: {currentPlayer.Id}), " +
    $"Player status: {currentPlayer.Status}");

// In GetNextPlayerToAnswer
_logger.LogInformation($"Finding next player to answer in game {gameRoom.Code}: " +
    $"Active players: {activePlayers.Count}, " +
    $"Players answered: {gameRoom.GameState.PlayersAnswered.Count}");
```

---

## Summary

This implementation ensures that:

1. **Disconnected players are automatically skipped** when their turn comes up
2. **Turn advancement only considers active players** in the rotation
3. **Question answering phase skips disconnected players** when determining who answers next
4. **Game ends gracefully** if all players disconnect
5. **Reconnected players rejoin the active rotation** automatically

The key principle is: **All turn advancement and player selection logic must filter by `PlayerStatus.Disconnected`** to ensure only active players participate in the game flow.

---

## Performance Considerations

- **Minimal overhead**: Filtering by `PlayerStatus.Disconnected` is a simple LINQ query
- **No database calls**: All filtering happens in-memory on the game room object
- **Logging**: Consider reducing logging verbosity in production for performance
- **Grace period**: The 5-minute grace period allows temporary disconnections without affecting game flow

---

## Future Enhancements

1. **Skip notification**: Show a toast when a disconnected player's turn is skipped
2. **Auto-reconnect prompt**: Show reconnection UI to disconnected players
3. **Spectator mode**: Allow disconnected players to watch as spectators
4. **Pause game option**: Let remaining players vote to pause and wait for reconnection