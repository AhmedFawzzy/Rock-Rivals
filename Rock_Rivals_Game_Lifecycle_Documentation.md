# Rock Rivals Game Lifecycle Documentation

## Table of Contents
1. [Overview](#overview)
2. [Game States and Phases](#game-states-and-phases)
3. [Detailed Game Flow](#detailed-game-flow)
4. [API Endpoints](#api-endpoints)
5. [SignalR Events](#signalr-events)
6. [Database Operations](#database-operations)
7. [Error Handling](#error-handling)
8. [Reconnection Logic](#reconnection-logic)
9. [Game Cleanup](#game-cleanup)

## Overview

Rock Rivals is a real-time multiplayer quiz game where players compete by answering questions from selected categories. The game supports up to 4 players and uses SignalR for real-time communication.

### Key Components:
- **GameHub**: SignalR hub handling real-time communication
- **GameService**: Core game logic and state management
- **GameStateService**: Turn management and game flow control
- **PlayerService**: Player management and connections
- **QuestionService**: Question and category management
- **ValidationService**: Input validation and game rules enforcement

## Game States and Phases

### Game Status Enum
```csharp
public enum GameStatus
{
    WaitingForPlayers = 1,  // Game created, waiting for players to join
    InProgress = 2,         // Game is actively being played
    Completed = 3,          // Game has ended
    Cancelled = 4           // Game was cancelled (creator left before start)
}
```

### Turn Phase Enum
```csharp
public enum TurnPhase
{
    SelectingQuestion = 1,  // Current player is selecting a question
    AnsweringQuestion = 2   // Players are answering the selected question
}
```

### Player Status Enum
```csharp
public enum PlayerStatus
{
    Active = 1,        // Player is actively participating
    Disconnected = 2,  // Player is temporarily disconnected
    Left = 3          // Player has permanently left the game
}
```

## Detailed Game Flow

### Phase 1: Game Creation and Setup

#### 1.1 Game Creation
```mermaid
sequenceDiagram
    participant C as Creator
    participant GH as GameHub
    participant GS as GameService
    participant DB as Database
    
    C->>GH: CreateGame(creatorName, gameName, maxPlayers, isPublic)
    GH->>GS: CreateGameAsync()
    GS->>DB: Store game data
    GS->>GH: Return GameRoom
    GH->>C: GameCreated event
    GH->>C: Add to SignalR group
```

**Steps:**
1. **Authentication Check**: Verify user is authenticated via JWT
2. **Validation**: Validate game creation parameters
3. **Game Code Generation**: Create unique 6-character game code
4. **Creator Setup**: Create creator as first player with `IsCreator = true`
5. **Database Storage**: Save game and player data
6. **SignalR Group**: Add creator to game's SignalR group
7. **Response**: Send `GameCreated` event with game details

#### 1.2 Category Selection (Optional)
```mermaid
sequenceDiagram
    participant C as Creator
    participant GH as GameHub
    participant QS as QuestionService
    
    C->>GH: SelectCategories(gameCode, categoryIds)
    GH->>QS: Validate categories
    QS->>GH: Return category details with images
    GH->>C: CategoriesSelected event
```

**Steps:**
1. **Validation**: Ensure categories exist and have questions
2. **Image URLs**: Generate image URLs for each category
3. **Storage**: Update game with selected categories
4. **Broadcast**: Send category details to all players

### Phase 2: Player Joining

#### 2.1 Player Join Flow
```mermaid
sequenceDiagram
    participant P as Player
    participant GH as GameHub
    participant GS as GameService
    participant VS as ValidationService
    
    P->>GH: JoinGame(gameCode, playerName)
    GH->>VS: ValidatePlayerJoin()
    VS->>GH: Validation result
    GH->>GS: JoinGameAsync()
    GS->>GH: Updated GameRoom
    GH->>P: GameJoined event
    GH->>All: PlayerJoined event
    GH->>All: GameRoomUpdated event
```

**Steps:**
1. **Authentication**: Get user ID from JWT token
2. **Game Availability**: Check if game accepts new players
3. **Validation**: Validate player name and game capacity
4. **Player Creation**: Add player with incremental `JoinOrder`
5. **SignalR Setup**: Add player to game group, set connection ID
6. **Notifications**: Broadcast player join to all participants
7. **State Sync**: Send current game state to new player

#### 2.2 Reconnection Handling
```mermaid
sequenceDiagram
    participant P as Player
    participant GH as GameHub
    participant PS as PlayerService
    
    P->>GH: JoinGameGroup(gameCode, playerId)
    GH->>PS: SetPlayerConnectionAsync()
    PS->>GH: Connection updated
    GH->>All: PlayerReconnected event
    GH->>P: Current game state
```

**Reconnection Features:**
- Automatic detection of returning players
- State synchronization for reconnected players
- Current question/turn information if game in progress
- Player status updates to other participants

### Phase 3: Game Start

#### 3.1 Starting the Game
```mermaid
sequenceDiagram
    participant C as Creator
    participant GH as GameHub
    participant GS as GameService
    participant GSS as GameStateService
    
    C->>GH: StartGame(gameCode)
    GH->>GS: StartGameAsync()
    GS->>GH: Game started
    GH->>All: GameStarted event
    GH->>GSS: StartFirstTurn()
    GSS->>All: TurnStarted event
```

**Start Requirements:**
- Minimum 2 players required
- Only creator can start the game
- Categories must be selected (if required)
- Game must be in `WaitingForPlayers` status

**Start Process:**
1. **Validation**: Check start requirements
2. **Status Update**: Change game status to `InProgress`
3. **Turn Order**: Establish player turn order by `JoinOrder`
4. **First Turn**: Creator starts as first player
5. **Timer**: Start turn timer (60 seconds for question selection)

### Phase 4: Gameplay Loop

#### 4.1 Question Selection Phase
```mermaid
sequenceDiagram
    participant CP as Current Player
    participant GH as GameHub
    participant QS as QuestionService
    
    CP->>GH: LoadCategoryQuestions(gameCode, categoryId)
    GH->>QS: GetQuestionsByCategory()
    QS->>GH: Available questions
    GH->>CP: CategoryQuestionsLoaded event
    
    CP->>GH: SelectQuestion(gameCode, questionId)
    GH->>GSS: StartAnsweringPhase()
    GSS->>All: QuestionSelected event
```

**Question Selection Rules:**
- Only current player can select questions
- Questions cannot be reused in the same game
- Player has 60 seconds to select
- If timeout occurs, turn advances to next player

#### 4.2 Answering Phase
```mermaid
sequenceDiagram
    participant P1 as Player 1
    participant P2 as Player 2
    participant GH as GameHub
    participant GSS as GameStateService
    
    GH->>All: QuestionSelected event (with 15s timer)
    P1->>GH: SubmitAnswer(gameCode, answerIndex)
    GH->>GSS: ProcessAnswer()
    GSS->>P2: NextPlayerTurn event (if P1 wrong)
    P2->>GH: SubmitAnswer(gameCode, answerIndex)
    GH->>GSS: ProcessAnswer()
    GSS->>All: QuestionEnded event
```

**Answering Rules:**
- Each player gets 15 seconds to answer
- Players answer in join order
- Correct answer = player continues their turn
- Wrong/no answer = next player gets a chance
- After all players answer or time out, question ends

#### 4.3 Scoring System
```csharp
// Scoring Logic
if (isCorrectAnswer)
{
    int points = question.Points; // Base points from question
    player.Score += points;
    
    // Player continues their turn (streak bonus)
    currentPlayerId = player.Id;
}
else
{
    // Move to next player in turn order
    currentPlayerId = GetNextPlayerId();
}
```

**Scoring Features:**
- Points awarded for correct answers only
- Player continues turn when answering correctly (streak system)
- Turn advances to next player for wrong answers
- Real-time score updates to all players

### Phase 5: Turn Management

#### 5.1 Turn Progression
```mermaid
stateDiagram-v2
    [*] --> SelectingQuestion
    SelectingQuestion --> AnsweringQuestion: Question Selected
    AnsweringQuestion --> SelectingQuestion: Correct Answer (Same Player)
    AnsweringQuestion --> SelectingQuestion: Wrong Answer (Next Player)
    SelectingQuestion --> GameEnd: No Questions Left
    AnsweringQuestion --> GameEnd: No Questions Left
```

#### 5.2 Timeout Handling
```mermaid
sequenceDiagram
    participant T as Timer
    participant GSS as GameStateService
    participant GH as GameHub
    
    T->>GSS: Selection timeout (60s)
    GSS->>GH: AdvanceTurn()
    GH->>All: TurnStarted (next player)
    
    T->>GSS: Answer timeout (15s)
    GSS->>GH: HandlePlayerTimeout()
    GH->>All: NextPlayerTurn event
```

**Timeout Rules:**
- **Question Selection**: 60 seconds, then turn advances
- **Answer Submission**: 15 seconds per player
- **Automatic Progression**: Game continues even with timeouts
- **Grace Period**: Brief delay before timeout enforcement

### Phase 6: Player Disconnection Handling

#### 6.1 Disconnection Detection
```mermaid
sequenceDiagram
    participant P as Player
    participant GH as GameHub
    participant GSS as GameStateService
    
    P-->>GH: Connection Lost
    GH->>GSS: HandlePlayerDisconnection()
    
    alt Current Player Disconnected
        GSS->>All: TurnReorganized event
        GSS->>All: NextPlayerTurn event
    else Other Player Disconnected
        GSS->>All: PlayerDisconnected event
    end
```

**Disconnection Scenarios:**
1. **Current Player Disconnects During Selection**: Turn immediately advances
2. **Current Player Disconnects During Answering**: Next player gets turn
3. **Non-Current Player Disconnects**: Game continues normally
4. **Creator Disconnects Before Start**: Game may be cancelled
5. **All Players Disconnect**: Game enters cleanup state

#### 6.2 Grace Period and Cleanup
```csharp
// Grace period for disconnected games
private const int GRACE_PERIOD_MINUTES = 5;

// Game is marked for cleanup if:
// 1. No active players for grace period
// 2. Creator disconnected before game start
// 3. Game completed
```

### Phase 7: Game Completion

#### 7.1 End Game Conditions
```mermaid
flowchart TD
    A[Check End Conditions] --> B{All Questions Used?}
    B -->|Yes| C[End Game]
    B -->|No| D{All Players Left?}
    D -->|Yes| C
    D -->|No| E{Time Limit Reached?}
    E -->|Yes| C
    E -->|No| F[Continue Game]
    
    C --> G[Calculate Final Scores]
    G --> H[Determine Winner]
    H --> I[Send GameEnded Event]
    I --> J[Update Database]
    J --> K[Schedule Cleanup]
```

**End Game Triggers:**
- All questions from selected categories used
- All players have left the game
- Game duration exceeds maximum time limit
- Manual termination by creator

#### 7.2 Final Results
```csharp
// Game End Event Structure
{
    "GameEnded": {
        "gameCode": "ABC123",
        "reason": "AllQuestionsUsed",
        "finalScores": [
            {
                "playerId": "player1",
                "playerName": "John",
                "score": 150,
                "rank": 1,
                "questionsAnswered": 12,
                "correctAnswers": 10
            }
        ],
        "winner": {
            "playerId": "player1",
            "playerName": "John",
            "score": 150
        },
        "gameStats": {
            "duration": "00:15:30",
            "totalQuestions": 15,
            "totalPlayers": 3
        }
    }
}
```

### Phase 8: Database Synchronization

#### 8.1 Cache-to-Database Sync
```mermaid
sequenceDiagram
    participant Cache as InMemoryStorage
    participant Sync as SyncService
    participant DB as Database
    
    Cache->>Sync: Game data changes
    Sync->>DB: Sync game state
    Sync->>DB: Sync player data
    Sync->>DB: Sync question usage
    
    Note over Sync: Runs every 3 seconds
    Note over Sync: Immediate sync on game end
```

**Sync Operations:**
1. **Game State**: Status, current player, phase
2. **Player Data**: Scores, status, connection info
3. **Question Usage**: Mark questions as used
4. **Game Statistics**: Duration, completion time

#### 8.2 Cleanup Process
```csharp
// Automatic cleanup triggers
public async Task CleanupCompletedGamesAsync()
{
    // Remove completed games older than 1 hour
    var cutoffTime = DateTime.UtcNow.AddHours(-1);
    
    // Remove games with no active players for > 5 minutes
    var gracePeriod = DateTime.UtcNow.AddMinutes(-5);
    
    // Clean up memory and database
}
```

## API Endpoints

### Game Management
| Method | Endpoint | Description |
|--------|----------|-------------|
| POST | `/api/Game/create` | Create new game |
| POST | `/api/Game/create-with-categories` | Create game with predefined categories |
| GET | `/api/Game/{gameCode}` | Get game status |
| POST | `/api/Game/{gameCode}/join` | Join existing game |
| POST | `/api/Game/{gameCode}/categories` | Select game categories |
| POST | `/api/Game/{gameCode}/start` | Start the game |
| DELETE | `/api/Game/{gameCode}/players/{playerId}` | Leave game |

### Player Management
| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/api/Player/check-active-game/{playerId}` | Check if player has active game |
| GET | `/api/Player/reconnect/{playerId}` | Get reconnection information |
| GET | `/api/Player/check-current-user-active-game` | Check current user's active game |

### Categories and Questions
| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/api/Category` | Get all categories with images |
| GET | `/api/Category/{categoryId}` | Get specific category |
| GET | `/api/Category/{categoryId}/questions` | Get category questions |
| POST | `/api/Category/{categoryId}/upload-image` | Upload category image |
| DELETE | `/api/Category/{categoryId}/image` | Delete category image |

## SignalR Events

### Client-to-Server Events
| Event | Parameters | Description |
|-------|------------|-------------|
| `CreateGame` | `creatorName, gameName, maxPlayers, isPublic` | Create new game |
| `CreateGameWithCategories` | `creatorName, categoryIds, gameName, maxPlayers, isPublic` | Create game with categories |
| `JoinGame` | `gameCode, playerName` | Join existing game |
| `SelectCategories` | `gameCode, categoryIds[]` | Select game categories |
| `StartGame` | `gameCode` | Start the game |
| `LoadCategoryQuestions` | `gameCode, categoryId` | Load questions for category |
| `SelectQuestion` | `gameCode, questionId` | Select question to answer |
| `SubmitAnswer` | `gameCode, answerIndex` | Submit answer |
| `LeaveGame` | `gameCode` | Leave current game |
| `NotifyPlayerTimeout` | `gameCode` | Notify of player timeout |

### Server-to-Client Events
| Event | Data | Description |
|-------|------|-------------|
| `GameCreated` | `{GameCode, Player, GameRoom}` | Game successfully created |
| `GameJoined` | `{Player, GameRoom}` | Successfully joined game |
| `PlayerJoined` | `Player` | New player joined game |
| `PlayerLeft` | `playerId` | Player left game |
| `PlayerReconnected` | `Player` | Player reconnected |
| `GameRoomUpdated` | `GameRoom` | Game room state updated |
| `CategoriesSelected` | `categories[]` | Categories selected for game |
| `GameStarted` | `{GameRoom, CurrentPlayer}` | Game has started |
| `TurnStarted` | `{CurrentPlayerId, TimeLimit, Phase, PlayerContinues}` | New turn started |
| `CategoryQuestionsLoaded` | `questions[]` | Questions loaded for category |
| `QuestionSelected` | `{Question, Answers, CurrentPlayerId, Points}` | Question selected for answering |
| `NextPlayerTurn` | `{PlayerId, PlayerName, TimeLimit, Reason}` | Next player's turn to answer |
| `QuestionEnded` | `{Results, UpdatedScores, NoOneAnsweredCorrectly}` | Question completed |
| `CorrectAnswerRevealed` | `{Question, CorrectAnswer, CorrectPlayerName, Points}` | Correct answer shown to all |
| `TurnReorganized` | `{PreviousPlayerId, NewPlayerId, Reason, TimeLimit}` | Turn reorganized due to disconnection |
| `GameEnded` | `{FinalScores, Winner, GameStats, Reason}` | Game completed |
| `Error` | `errorMessage` | Error occurred |

## Database Operations

### Game Tables
- **Rock_Rivals_Games**: Game metadata and status
- **Rock_Rivals_Active_Game_Players**: Player participation and scores
- **Rock_Rivals_Active_Game_Questions**: Question usage tracking
- **Rock_Rivals_Game_State**: Current game state and turn info

### Stored Procedures
- `Rock_Rivals_Manage_Games`: Game CRUD operations
- `Rock_Rivals_Manage_Active_Game_Players`: Player management
- `Rock_Rivals_Manage_Active_Game_Questions`: Question tracking
- `Rock_Rivals_Definition_Categories`: Category management
- `Rock_Rivals_Manage_Categories`: Category retrieval
- `Rock_Rivals_Manage_Questions`: Question management

## Error Handling

### Validation Errors
- **Game Creation**: Invalid parameters, user not authenticated
- **Player Join**: Game full, already started, invalid name
- **Game Start**: Not enough players, categories not selected
- **Question Selection**: Not current player, question already used
- **Answer Submission**: Not in answering phase, invalid answer index

### Connection Errors
- **SignalR Disconnection**: Automatic reconnection attempts
- **Database Errors**: Retry logic with exponential backoff
- **Timeout Errors**: Graceful handling with turn advancement

### Recovery Mechanisms
- **State Synchronization**: Regular cache-to-database sync
- **Orphaned Games**: Automatic cleanup after grace period
- **Connection Recovery**: Rejoin mechanisms for disconnected players

## Reconnection Logic

### Detection
```csharp
// Player reconnection detection
public async Task<bool> IsReconnection(string userId, string gameCode)
{
    var existingPlayer = await GetPlayerByUserIdAndGameCode(userId, gameCode);
    return existingPlayer != null && existingPlayer.Status != PlayerStatus.Left;
}
```

### State Recovery
1. **Connection Update**: Map new connection ID to existing player
2. **Status Sync**: Send current game state to reconnected player
3. **Turn Info**: If game in progress, send current turn/question
4. **Notification**: Inform other players of reconnection

### Grace Period
- **Active Games**: 5-minute grace period for reconnection
- **Completed Games**: 1-hour retention for statistics
- **Abandoned Games**: Immediate cleanup if all players disconnect

## Game Cleanup

### Automatic Cleanup Triggers
1. **Completed Games**: After 1 hour retention period
2. **Abandoned Games**: All players disconnected for 5+ minutes
3. **Stale Games**: Created but never started after 30 minutes
4. **Error States**: Games in inconsistent state

### Cleanup Process
```csharp
public async Task CleanupGameAsync(string gameCode)
{
    // 1. Remove from memory cache
    _storage.RemoveGameRoom(gameCode);
    
    // 2. Update database status
    await _rockRivalsService.MarkGameAsCleanedUp(gameCode);
    
    // 3. Remove SignalR groups
    await _hubContext.Groups.RemoveFromGroupAsync(connectionId, gameCode);
    
    // 4. Log cleanup action
    _logger.LogInformation($"Game {gameCode} cleaned up successfully");
}
```

### Retention Policy
- **Active Games**: Kept in memory until completion or abandonment
- **Completed Games**: Database retention for statistics and history
- **Game Logs**: Retained for debugging and analytics
- **Player Data**: Personal data cleaned according to privacy policy

## Performance Considerations

### Memory Management
- **In-Memory Cache**: Stores active games only
- **Automatic Cleanup**: Removes inactive games
- **Connection Tracking**: Efficient player-connection mapping

### Database Optimization
- **Batch Operations**: Sync multiple changes together
- **Indexing**: Optimized queries for game lookups
- **Connection Pooling**: Efficient database connections

### Real-Time Performance
- **SignalR Groups**: Efficient message broadcasting
- **Event Debouncing**: Prevent duplicate events
- **Timeout Management**: Precise timing for game flow

---

*This document covers the complete Rock Rivals game lifecycle. For technical implementation details, refer to the source code and API documentation.*
