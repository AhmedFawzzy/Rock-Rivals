# Smart Sync System Documentation

## Overview
The Smart Sync System prevents redundant database operations by tracking what data has already been synced from the cache to the database. This eliminates duplicate entries and improves performance.

## How It Works

### 1. Sync Status Tracking
Each game has a `SyncStatus` object that tracks:
- `GameSynced`: Whether the game itself has been synced
- `PlayersSynced`: Whether player data has been synced
- `QuestionsSynced`: Whether question usage has been synced
- `GameStateSynced`: Whether game state has been synced
- Timestamps for each sync operation

### 2. Smart Sync Logic
```csharp
// Only sync if not already synced
if (!syncStatus.GameSynced)
{
    await CreateGameInDatabaseAsync(gameRoom);
    _storage.MarkGameSynced(gameCode);
}
```

### 3. Incremental Updates
When data changes, the system can reset specific sync flags:
```csharp
// When a player joins
await _syncService.HandleDataChangeAsync(gameCode, "player_joined");
// This resets PlayersSynced = false and re-syncs only player data
```

## API Endpoints

### Get Sync Status
```
GET /api/sync/status/{gameCode}
```
Returns the current sync status for a specific game.

### Handle Data Changes
```
POST /api/sync/handle-change/{gameCode}
Body: "player_joined" | "player_left" | "question_used" | "game_state_changed"
```
Triggers incremental sync for specific data changes.

### Manual Sync
```
POST /api/sync/sync-game/{gameCode}
```
Forces a full sync of a specific game.

## Benefits

1. **No Redundant Data**: Prevents duplicate entries in the database
2. **Performance**: Only syncs what's changed
3. **Efficiency**: Reduces database load and network traffic
4. **Reliability**: Tracks sync status for monitoring and debugging
5. **Flexibility**: Supports both full and incremental syncs

## Usage Examples

### Automatic Sync (Every 3 seconds)
The background service automatically syncs new data only:
```csharp
// First run: Creates game, players, questions, state
// Subsequent runs: Skips already synced data
```

### Manual Incremental Sync
```csharp
// When a player joins a game
await _syncService.HandleDataChangeAsync("GAME123", "player_joined");
// Only re-syncs player data, skips game, questions, state
```

### Monitoring
```csharp
var status = _syncService.GetSyncStatus("GAME123");
Console.WriteLine($"Game synced: {status.GameSynced}");
Console.WriteLine($"Players synced: {status.PlayersSynced}");
```

## Configuration

The sync interval can be adjusted in `StartupSyncService.cs`:
```csharp
private readonly TimeSpan _syncInterval = TimeSpan.FromSeconds(3); // Change this value
```

## Error Handling

- Failed syncs don't mark data as synced
- Retry logic on next sync cycle
- Comprehensive logging for debugging
- Graceful handling of database connection issues
