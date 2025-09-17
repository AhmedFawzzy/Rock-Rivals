# Rock Rivals JSON Logging System

## Overview

The Rock Rivals game includes a comprehensive JSON logging system that captures detailed game state information throughout the entire game lifecycle. This system provides real-time insights into player behavior, game flow, and system performance.

## Features

### ✅ **Implemented Features**

- **Structured JSON Logging**: All events logged in structured JSON format
- **Real-time Event Capture**: Events logged as they happen during gameplay
- **File-based Storage**: Logs stored in organized files with daily rotation
- **RESTful API**: Complete API for log retrieval, filtering, and analysis
- **Rich Metadata**: Comprehensive game state information with each event
- **Event Type Filtering**: Filter logs by specific event types
- **Game-specific Logs**: Retrieve logs for individual games
- **Statistics & Analytics**: Built-in statistics and metrics
- **Export Functionality**: Export logs for external analysis
- **Authentication**: Secure access to log data

## Log Event Types

### **Game Lifecycle Events**
- `GameCreated` - New game creation
- `GameStarted` - Game begins
- `GameCompleted` - Game ends with results
- `GameStateSnapshot` - Periodic state captures

### **Player Events**
- `PlayerJoined` - Player joins game
- `PlayerLeft` - Player leaves game  
- `PlayerDisconnected` - Player connection lost
- `PlayerReconnected` - Player reconnects

### **Gameplay Events**
- `CategoriesSelected` - Categories chosen for game
- `TurnStarted` - New player turn begins
- `QuestionSelected` - Question chosen by player
- `AnswerSubmitted` - Player submits answer
- `QuestionCompleted` - All players finished answering
- `TurnTimeout` - Player turn times out
- `TurnReorganized` - Turn order changed due to disconnection

## JSON Log Structure

### **Base Event Structure**
```json
{
  "eventId": "123e4567-e89b-12d3-a456-426614174000",
  "timestamp": "2025-01-15T14:30:00.000Z",
  "gameCode": "ABC123",
  "eventType": "PlayerJoined",
  "gameStatus": "WaitingForPlayers",
  "currentPhase": "SelectingQuestion",
  "currentPlayerId": "player-123",
  "playerCount": 3,
  "activePlayers": 3,
  "gameCreatedAt": "2025-01-15T14:25:00.000Z",
  "gameDuration": "00:05:00",
  "eventData": { ... },
  "playerDetails": [ ... ],
  "selectedCategories": [ ... ],
  "currentQuestion": { ... },
  "metadata": { ... }
}
```

### **Event Data Examples**

#### **Game Creation Event**
```json
{
  "eventType": "GameCreated",
  "eventData": {
    "creatorId": "user-456",
    "gameName": "Friday Night Quiz",
    "maxPlayers": 4,
    "isPublic": true,
    "createdAt": "2025-01-15T14:25:00.000Z"
  }
}
```

#### **Player Join Event**
```json
{
  "eventType": "PlayerJoined",
  "eventData": {
    "playerId": "player-789",
    "playerName": "John Doe",
    "isCreator": false,
    "joinOrder": 2,
    "joinedAt": "2025-01-15T14:26:00.000Z"
  }
}
```

#### **Question Selection Event**
```json
{
  "eventType": "QuestionSelected",
  "currentQuestion": {
    "questionId": 42,
    "categoryId": 1,
    "questionText": "Which band released the album 'Led Zeppelin IV'?",
    "points": 10,
    "correctAnswerIndex": 0,
    "answers": ["Led Zeppelin", "Black Sabbath", "Deep Purple", "Pink Floyd"],
    "selectedAt": "2025-01-15T14:30:00.000Z",
    "timeLimit": 15
  },
  "eventData": {
    "selectorId": "player-123",
    "selectorName": "Alice",
    "selectedAt": "2025-01-15T14:30:00.000Z"
  }
}
```

#### **Answer Submission Event**
```json
{
  "eventType": "AnswerSubmitted",
  "eventData": {
    "questionId": 42,
    "playerId": "player-789",
    "playerName": "John Doe",
    "answerIndex": 0,
    "answerText": "Led Zeppelin",
    "isCorrect": true,
    "pointsAwarded": 10,
    "submittedAt": "2025-01-15T14:30:05.000Z",
    "newScore": 25
  }
}
```

#### **Game Completion Event**
```json
{
  "eventType": "GameCompleted",
  "eventData": {
    "completedAt": "2025-01-15T14:45:00.000Z",
    "reason": "AllQuestionsUsed",
    "duration": "00:20:00",
    "winner": {
      "id": "player-123",
      "name": "Alice",
      "score": 85
    },
    "finalScores": [
      {
        "rank": 1,
        "playerId": "player-123",
        "playerName": "Alice",
        "score": 85,
        "questionsAnswered": 12,
        "correctAnswers": 9
      }
    ],
    "totalQuestions": 15,
    "totalPlayers": 3
  }
}
```

## File Storage Structure

### **Directory Organization**
```
logs/
└── game-states/
    ├── game_ABC123_2025-01-15.json
    ├── game_DEF456_2025-01-15.json
    ├── game_GHI789_2025-01-16.json
    └── exports/
        └── game_ABC123_export_20250115_143000.json
```

### **File Naming Convention**
- **Daily Logs**: `game_{gameCode}_{YYYY-MM-DD}.json`
- **Exports**: `game_{gameCode}_export_{YYYYMMDD_HHMMSS}.json`

### **File Format**
Each log file contains one JSON event per line (JSONL format):
```
{"eventId":"...", "timestamp":"...", "eventType":"GameCreated", ...}
{"eventId":"...", "timestamp":"...", "eventType":"PlayerJoined", ...}
{"eventId":"...", "timestamp":"...", "eventType":"GameStarted", ...}
```

## REST API Endpoints

### **Authentication Required**
All endpoints require a valid JWT token in the Authorization header:
```
Authorization: Bearer {jwt_token}
```

### **Log Retrieval Endpoints**

#### **Get Game Logs**
```http
GET /api/GameLogs/game/{gameCode}?fromTime=2025-01-15T14:00:00Z&toTime=2025-01-15T15:00:00Z
```
**Response**: Array of log events for the specified game

#### **Get Recent Logs**
```http
GET /api/GameLogs/recent?count=100&eventType=PlayerJoined
```
**Response**: Recent log events across all games

#### **Get Events by Type**
```http
GET /api/GameLogs/events/GameCreated?count=50
```
**Response**: Recent events of the specified type

### **Statistics Endpoints**

#### **Game Statistics**
```http
GET /api/GameLogs/game/{gameCode}/stats
```
**Response**:
```json
{
  "gameCode": "ABC123",
  "totalEvents": 45,
  "gameDuration": "00:20:15",
  "firstEvent": "2025-01-15T14:25:00.000Z",
  "lastEvent": "2025-01-15T14:45:15.000Z",
  "eventTypes": [
    {"eventType": "AnswerSubmitted", "count": 15},
    {"eventType": "TurnStarted", "count": 8}
  ],
  "playerJoins": 3,
  "playerLeaves": 1,
  "questionsAnswered": 12,
  "gameStatus": "Completed",
  "maxPlayers": 3,
  "uniqueEvents": 8
}
```

#### **Overall Statistics**
```http
GET /api/GameLogs/stats
```
**Response**:
```json
{
  "totalRecentEvents": 1250,
  "uniqueGames": 45,
  "eventTypes": [
    {"eventType": "AnswerSubmitted", "count": 450},
    {"eventType": "TurnStarted", "count": 180}
  ],
  "lastHourEvents": 67,
  "last24HourEvents": 892,
  "averagePlayersPerGame": 2.8
}
```

### **Export Endpoints**

#### **Export Game Logs**
```http
POST /api/GameLogs/game/{gameCode}/export?format=json
```
**Response**: File download with complete game logs

### **Custom Logging**

#### **Log Custom Event**
```http
POST /api/GameLogs/custom
```
**Body**:
```json
{
  "gameCode": "ABC123",
  "eventType": "CustomEvent",
  "eventData": {
    "customProperty": "customValue"
  },
  "metadata": {
    "source": "TestScript",
    "version": "1.0"
  }
}
```

## Configuration

### **appsettings.json**
```json
{
  "GameLogs": {
    "Directory": "logs/game-states",
    "RetentionDays": 30,
    "MaxFileSizeMB": 100
  }
}
```

### **Environment Variables**
- `GAMELOGS_DIRECTORY`: Override log directory path
- `GAMELOGS_RETENTIONDAYS`: Override retention period

## Integration Points

### **GameHub Integration**
The logging system is integrated into the GameHub at key points:

```csharp
// Game creation
await _gameStateLogger.LogGameCreatedAsync(gameRoom, userId);

// Player events
await _gameStateLogger.LogPlayerJoinedAsync(gameRoom, newPlayer);
await _gameStateLogger.LogPlayerDisconnectedAsync(gameCode, player, reason);

// Game flow
await _gameStateLogger.LogGameStartedAsync(gameRoom);
await _gameStateLogger.LogQuestionSelectedAsync(gameRoom, question, selector);
await _gameStateLogger.LogAnswerSubmittedAsync(gameRoom, question, player, answerIndex, isCorrect, points);
```

### **Service Integration**
Other services can also log events:

```csharp
// Custom event logging
await _gameStateLogger.LogGameEventAsync(gameCode, "CustomEvent", eventData, metadata);

// State snapshots
await _gameStateLogger.LogGameStateSnapshotAsync(gameRoom, "PeriodicSnapshot");
```

## Use Cases

### **Game Analytics**
- Player engagement metrics
- Question difficulty analysis
- Game duration patterns
- Player retention analysis

### **Debugging**
- Game state reconstruction
- Error investigation
- Performance monitoring
- Flow analysis

### **Business Intelligence**
- Popular categories
- Peak playing times
- User behavior patterns
- Feature usage statistics

### **Compliance & Auditing**
- Game fairness verification
- Player action tracking
- System behavior audit
- Security monitoring

## Performance Considerations

### **Asynchronous Logging**
- All logging operations are asynchronous
- Non-blocking game performance
- Queued write operations

### **File Rotation**
- Daily log file creation
- Automatic cleanup after retention period
- Manageable file sizes

### **Memory Efficiency**
- Streaming JSON writing
- No in-memory log accumulation
- Efficient serialization

## Testing

### **Manual Testing**
Use the provided PowerShell script:
```bash
.\test_game_logging.ps1
```

### **Unit Testing**
```csharp
[Test]
public async Task LogGameCreatedAsync_Should_CreateLogEntry()
{
    // Arrange
    var gameRoom = CreateTestGameRoom();
    
    // Act
    await _gameStateLogger.LogGameCreatedAsync(gameRoom, "user123");
    
    // Assert
    var logs = await _gameStateLogger.GetGameLogsAsync(gameRoom.Code);
    Assert.That(logs.Count, Is.EqualTo(1));
    Assert.That(logs[0].EventType, Is.EqualTo("GameCreated"));
}
```

### **Integration Testing**
```csharp
[Test]
public async Task CompleteGameFlow_Should_LogAllEvents()
{
    // Test complete game lifecycle logging
    // Verify all expected events are captured
}
```

## Security

### **Access Control**
- Authentication required for all endpoints
- Role-based access to sensitive logs
- Audit trail for log access

### **Data Privacy**
- No sensitive personal data in logs
- Player IDs instead of personal information
- Configurable data retention

### **File Security**
- Restricted file system permissions
- Secure log directory access
- Encrypted storage option available

## Monitoring & Alerts

### **Log Monitoring**
- File system space monitoring
- Log write failure alerts
- Performance metric tracking

### **Health Checks**
```csharp
// Health check endpoint
GET /health/logging
```

### **Metrics**
- Events per second
- File write latency
- Storage utilization
- Error rates

## Troubleshooting

### **Common Issues**

#### **No Logs Generated**
- Check game is running and players are active
- Verify log directory permissions
- Check service registration in DI container

#### **Log File Access Errors**
- Verify directory exists and is writable
- Check file locking issues
- Review file system permissions

#### **Missing Events**
- Check exception logs for logging errors
- Verify event triggers in game flow
- Review async operation completion

### **Debug Commands**
```bash
# Check log directory
ls -la logs/game-states/

# View recent log entries
tail -f logs/game-states/game_ABC123_2025-01-15.json

# Validate JSON format
jq . logs/game-states/game_ABC123_2025-01-15.json
```

## Future Enhancements

### **Planned Features**
- Real-time log streaming via SignalR
- Advanced analytics dashboard
- Machine learning insights
- Custom event definitions
- Log aggregation across instances
- Elasticsearch integration
- Grafana dashboard templates

### **Performance Optimizations**
- Batched log writing
- Compressed log storage
- Distributed logging
- Log shipping to external systems

---

*This documentation covers the complete JSON logging system for Rock Rivals. The system provides comprehensive insights into game behavior and player interactions for analytics, debugging, and business intelligence purposes.*
