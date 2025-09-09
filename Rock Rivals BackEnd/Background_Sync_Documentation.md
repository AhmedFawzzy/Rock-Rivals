# Background Sync System Documentation

## Overview

The Rock Rivals application now includes a comprehensive background synchronization system that automatically syncs data from the in-memory cache to the database using Hangfire. This ensures data persistence and provides a reliable backup mechanism.

## Architecture

### Components

1. **Hangfire** - Background job processing framework
2. **CacheToDatabaseSyncService** - Main synchronization service
3. **SyncController** - API endpoints for manual sync operations
4. **Recurring Jobs** - Automated sync tasks

### Data Flow

```
In-Memory Cache (InMemoryStorage) 
    ↓ (Background Sync)
Database (via RockRivalsService)
    ↓ (API Access)
Frontend Applications
```

## Services

### ICacheToDatabaseSyncService

The main interface for cache-to-database synchronization operations:

- `SyncAllGameDataAsync()` - Syncs all active game rooms
- `SyncGameRoomAsync(string gameCode)` - Syncs a specific game room
- `SyncPlayerDataAsync(string gameCode)` - Syncs player data for a game
- `SyncQuestionUsageAsync(string gameCode)` - Syncs used questions
- `SyncGameStateAsync(string gameCode)` - Syncs current game state
- `CleanupCompletedGamesAsync()` - Removes completed games from cache

### CacheToDatabaseSyncService

Implementation of the sync service that handles:

1. **Game Creation/Updates**
   - Creates new games in database if they don't exist
   - Updates existing games with current state
   - Handles game status changes

2. **Player Management**
   - Creates new players in database
   - Updates player scores and status
   - Maintains player-game relationships

3. **Question Tracking**
   - Records which questions have been used
   - Prevents duplicate question usage
   - Maintains game-question relationships

4. **Game State Persistence**
   - Saves current turn information
   - Tracks game progress
   - Maintains game status

## Background Jobs

### Startup Sync

1. **Automatic Startup Sync**
   - **Trigger**: When the application starts
   - **Purpose**: Ensures all existing game data is synced to database on startup
   - **Function**: `SyncAllGameDataAsync()`
   - **Implementation**: `StartupSyncService` hosted service

### Manual Jobs

- **Immediate Sync**: Triggered via API endpoints
- **On-Demand Sync**: Queued for immediate processing when needed

## API Endpoints

### SyncController

- `POST /api/sync/sync-all` - Manually sync all games
- `POST /api/sync/sync-game/{gameCode}` - Sync specific game
- `POST /api/sync/cleanup-completed` - Cleanup completed games
- `POST /api/sync/trigger-sync` - Queue immediate sync job
- `GET /api/sync/status` - Get sync service status

## Hangfire Dashboard

Access the Hangfire dashboard at: `/hangfire`

Features:
- View all background jobs
- Monitor job execution status
- View job history and logs
- Manually trigger jobs
- Monitor recurring job schedules

## Configuration

### Connection String

The system uses the `DefaultConnection` connection string from `appsettings.json`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=OnlineGame3_DB;Trusted_Connection=true;MultipleActiveResultSets=true"
  }
}
```

### Hangfire Storage

Uses SQL Server storage with optimized settings:
- Command batch timeout: 5 minutes
- Sliding invisibility timeout: 5 minutes
- Queue poll interval: Zero (immediate)
- Recommended isolation level
- Global locks disabled for better performance

## Data Synchronization Details

### Game Data Sync

1. **Game Creation**
   - Creates game record in `Rock_Rivals_Definition_Active_Game`
   - Creates creator player record
   - Adds selected categories
   - Sets initial game state

2. **Game Updates**
   - Updates game status (Waiting → InProgress → Ended)
   - Updates player counts and scores
   - Tracks game completion time

### Player Data Sync

1. **Player Creation**
   - Creates player record in `Rock_Rivals_Definition_Active_Game_Players`
   - Sets join order and initial status
   - Links to game and creator status

2. **Player Updates**
   - Updates player scores
   - Tracks questions answered
   - Updates connection status

### Question Usage Sync

1. **Question Tracking**
   - Records used questions in `Rock_Rivals_Definition_Active_Game_Questions`
   - Prevents question reuse
   - Links questions to games and categories

### Game State Sync

1. **Turn Management**
   - Tracks current player turn
   - Updates game phase (SelectingQuestion, AnsweringQuestion, ShowingResults)
   - Maintains turn order

## Error Handling

### Logging

All sync operations are logged with appropriate levels:
- **Information**: Successful operations
- **Warning**: Non-critical issues
- **Error**: Failed operations with full exception details

### Resilience

- Individual game sync failures don't affect other games
- Failed jobs are automatically retried by Hangfire
- Database connection issues are handled gracefully
- Cache operations continue even if sync fails

## Performance Considerations

### Optimization

1. **Batch Operations**: Multiple games synced in parallel
2. **Incremental Updates**: Only changed data is synced
3. **Efficient Queries**: Uses stored procedures for database operations
4. **Connection Pooling**: Reuses database connections

### Monitoring

- Job execution times are logged
- Failed jobs are tracked and can be retried
- Dashboard provides real-time monitoring
- API endpoints allow manual intervention

## Usage Examples

### Manual Sync

```bash
# Sync all games
curl -X POST https://localhost:7000/api/sync/sync-all

# Sync specific game
curl -X POST https://localhost:7000/api/sync/sync-game/ABC123

# Trigger immediate sync job
curl -X POST https://localhost:7000/api/sync/trigger-sync

# Check sync status
curl -X GET https://localhost:7000/api/sync/status
```

### Dashboard Access

Navigate to `https://localhost:7000/hangfire` to:
- View job execution history
- Monitor recurring job schedules
- Manually trigger jobs
- View job details and logs

## Troubleshooting

### Common Issues

1. **Database Connection Errors**
   - Check connection string in appsettings.json
   - Verify database server is running
   - Check network connectivity

2. **Sync Failures**
   - Check Hangfire dashboard for error details
   - Review application logs
   - Verify database schema matches expectations

3. **Performance Issues**
   - Monitor job execution times
   - Check database performance
   - Consider adjusting sync frequency

### Logs

All sync operations are logged with detailed information:
- Operation start/completion times
- Number of records processed
- Error details with stack traces
- Performance metrics

## Future Enhancements

### Potential Improvements

1. **Real-time Sync**: Sync on every game state change
2. **Conflict Resolution**: Handle concurrent modifications
3. **Data Compression**: Compress large game states
4. **Backup Strategy**: Automated database backups
5. **Metrics Collection**: Detailed performance metrics
6. **Alerting**: Notifications for sync failures

### Scalability

The system is designed to handle:
- Multiple concurrent games
- High-frequency updates
- Large numbers of players
- Extended game sessions
- Database failover scenarios
