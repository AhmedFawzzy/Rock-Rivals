# Rock Rivals - Database Entities & CRUD Operations Documentation

## Overview
This document outlines all database entities, their properties, relationships, and CRUD operations for the Rock Rivals multiplayer trivia game system.

---

## Entity Relationships Diagram
```
GameRoom (1) ←→ (Many) Player
GameRoom (1) ←→ (1) GameState
Category (1) ←→ (Many) QuestionCard
QuestionCard (1) ←→ (Many) Answer
```

---

## 1. GameRoom Entity

### Properties
| Property | Type | Description | Constraints |
|----------|------|-------------|-------------|
| `Id` | string (GUID) | Unique identifier | Primary Key |
| `Code` | string | Unique game code (6 characters) | Unique, Required |
| `Name` | string | Game room name | Required |
| `CreatorId` | string | Reference to creator player | Foreign Key to Player |
| `Status` | GameStatus enum | Game state | Waiting, InProgress, Ended |
| `SelectedCategories` | List<int> | Selected category IDs | Foreign Keys to Category |
| `CurrentTurn` | int | Current turn number | Default: 0 |
| `CreatedAt` | DateTime | Creation timestamp | Auto-generated |
| `GameState` | GameState | Current game state | One-to-One relationship |
| `UsedQuestionIds` | List<int> | Questions already used | Foreign Keys to QuestionCard |
| `Mode` | GameMode enum | Game mode | TurnMode, etc. |
| `MaxPlayers` | int | Maximum players allowed | Default: 4, Range: 2-4 |
| `IsPublic` | bool | Public/private game | Default: true |
| `GracePeriodEndTime` | DateTime? | Grace period for creator disconnect | Nullable |
| `IsStaticRoom` | bool | Persistent room flag | Default: false |
| `LastActivity` | DateTime | Last activity timestamp | Auto-updated |

### CRUD Operations

#### CREATE Operations
**API Endpoints:**
- `POST /api/game/create`
  - **Purpose:** Create new game room
  - **Payload:** `CreateGameRequest` (creatorName, gameName, maxPlayers, isPublic)
  - **Returns:** `GameRoomDto`

- `POST /api/game/create-with-categories`
  - **Purpose:** Create game room with pre-selected categories
  - **Payload:** `CreateGameWithCategoriesRequest` (creatorName, categoryIds, gameName, maxPlayers, isPublic)
  - **Returns:** `GameRoomDto`

**SignalR Hub:**
- `CreateGame(creatorName, gameName, maxPlayers, isPublic)`
- `CreateGameWithCategories(creatorName, categoryIds, gameName, maxPlayers, isPublic)`

#### READ Operations
**API Endpoints:**
- `GET /api/game/{gameCode}`
  - **Purpose:** Get game room status and details
  - **Returns:** `GameRoomDto`

**SignalR Events:**
- `GameRoomUpdated` - Real-time game room updates
- `GameJoined` - Game room details sent to joining player

#### UPDATE Operations
**API Endpoints:**
- `POST /api/game/{gameCode}/categories`
  - **Purpose:** Select categories for the game
  - **Payload:** `SelectCategoriesRequest` (categoryIds)

- `POST /api/game/{gameCode}/start`
  - **Purpose:** Start the game
  - **Payload:** `StartGameRequest` (creatorId)
  - **Validation:** Requires exact player count, categories selected

**SignalR Hub:**
- `SelectCategories(gameCode, categoryIds)`
- `StartGame(gameCode)`

**Automatic Updates:**
- Status changes (Waiting → InProgress → Ended)
- Player count updates
- Turn progression
- Question usage tracking

#### DELETE Operations
**Automatic Cleanup:**
- Non-static rooms: Removed when all players leave
- Static rooms: Kept alive, cleaned up after inactivity period
- Grace period: Creator disconnect allows 5-second rejoin window

---

## 2. Player Entity

### Properties
| Property | Type | Description | Constraints |
|----------|------|-------------|-------------|
| `Id` | string (GUID) | Unique identifier | Primary Key |
| `Name` | string | Player display name | Required, Unique per game |
| `GameRoomId` | string | Reference to game room | Foreign Key to GameRoom |
| `Score` | int | Current score | Default: 0 |
| `IsCreator` | bool | Creator flag | Default: false |
| `JoinOrder` | int | Join sequence number | Auto-incremented |
| `ConnectionId` | string | SignalR connection ID | For real-time communication |
| `Status` | PlayerStatus enum | Player state | Waiting, Active, Disconnected |
| `LastActivity` | DateTime | Last activity timestamp | Auto-updated |

### CRUD Operations

#### CREATE Operations
**API Endpoints:**
- `POST /api/game/{gameCode}/join`
  - **Purpose:** Join existing game room
  - **Payload:** `JoinGameRequest` (playerName)
  - **Returns:** `PlayerDto`

**SignalR Hub:**
- `JoinGame(gameCode, playerName)`

#### READ Operations
**Embedded in:**
- `GameRoomDto` responses
- `GameJoined` events
- `PlayerJoined` events

#### UPDATE Operations
**SignalR Events:**
- Score updates via `PlayerAnswered` events
- Status changes via `PlayerDisconnected` events
- Connection updates via `PlayerReconnected` events

**Automatic Updates:**
- Score increments on correct answers
- Status changes on connection/disconnection
- Creator reassignment when original creator leaves

#### DELETE Operations
**API Endpoints:**
- `DELETE /api/game/{gameCode}/players/{playerId}`
  - **Purpose:** Leave game room
  - **Returns:** Success confirmation

**SignalR Hub:**
- `LeaveGame(gameCode)`

**Automatic Cleanup:**
- Player removed on disconnect (non-static rooms)
- Player data cleaned up when game ends

---

## 3. GameState Entity

### Properties
| Property | Type | Description | Constraints |
|----------|------|-------------|-------------|
| `CurrentPlayerId` | string | Current player's turn | Foreign Key to Player |
| `TurnStartTime` | DateTime | Turn start timestamp | Auto-updated |
| `QuestionInProgress` | bool | Question active flag | Default: false |
| `PlayersAnswered` | List<string> | Players who answered | Player IDs |
| `CurrentPhase` | TurnPhase enum | Current game phase | SelectingQuestion, AnsweringQuestion |
| `CurrentQuestionId` | int? | Current question ID | Foreign Key to QuestionCard, Nullable |
| `PlayerAnswers` | Dictionary<string, int> | Player answer mapping | PlayerId → AnswerIndex |
| `QuestionStartTime` | DateTime | Question start timestamp | Auto-updated |
| `IsQuestionRepeated` | bool | Question repeat flag | Default: false |
| `QuestionRepeatCount` | int | Question repeat counter | Default: 0 |

### CRUD Operations

#### CREATE Operations
**Automatic:**
- Created with GameRoom creation
- Initialized with default values

#### READ Operations
**Embedded in:**
- `GameRoomDto` responses
- `TurnStarted` events
- `QuestionSelected` events

#### UPDATE Operations
**SignalR Hub:**
- `SelectQuestion(gameCode, questionId)` - Updates current question
- `SubmitAnswer(gameCode, answerIndex)` - Records player answers
- `StartGame(gameCode)` - Initializes game state

**Automatic Updates:**
- Phase transitions (SelectingQuestion ↔ AnsweringQuestion)
- Turn progression
- Answer recording
- Timer management

#### DELETE Operations
**Not applicable** - GameState is part of GameRoom lifecycle

---

## 4. Category Entity

### Properties
| Property | Type | Description | Constraints |
|----------|------|-------------|-------------|
| `Id` | int | Unique identifier | Primary Key, Auto-increment |
| `Name` | string | Category name | Required |
| `Description` | string | Category description | Optional |
| `QuestionCards` | List<QuestionCard> | Questions in category | One-to-Many relationship |

### CRUD Operations

#### CREATE Operations
**Static Data:**
- Pre-populated from `CategoriesData.cs`
- No dynamic creation in current implementation

#### READ Operations
**API Endpoints:**
- `GET /api/category`
  - **Purpose:** Get all available categories
  - **Returns:** `List<CategoryDto>`

- `GET /api/category/{categoryId}`
  - **Purpose:** Get specific category details
  - **Returns:** `CategoryDto`

- `GET /api/category/{categoryId}/questions`
  - **Purpose:** Get questions for specific category
  - **Parameters:** `gameCode` (optional, for usage tracking)
  - **Returns:** `List<QuestionDto>`

**SignalR Hub:**
- `SelectCategories(gameCode, categoryIds)` - Reads categories for selection

#### UPDATE Operations
**Not applicable** - Categories are static reference data

#### DELETE Operations
**Not applicable** - Categories are static reference data

---

## 5. QuestionCard Entity

### Properties
| Property | Type | Description | Constraints |
|----------|------|-------------|-------------|
| `Id` | int | Unique identifier | Primary Key, Auto-increment |
| `CategoryId` | int | Reference to category | Foreign Key to Category |
| `Question` | string | Question text | Required |
| `Answers` | List<Answer> | Answer options | One-to-Many relationship |
| `CorrectAnswerIndex` | int | Index of correct answer | Range: 0-3 |
| `IsUsed` | bool | Usage flag | Default: false |
| `Points` | int | Points value | Default: 100 |

### CRUD Operations

#### CREATE Operations
**Static Data:**
- Pre-populated from `QuestionsData.cs`
- No dynamic creation in current implementation

#### READ Operations
**API Endpoints:**
- `GET /api/category/{categoryId}/questions`
  - **Purpose:** Get questions by category
  - **Returns:** `List<QuestionDto>` with usage status

**SignalR Hub:**
- `SelectQuestion(gameCode, questionId)` - Get specific question
- `LoadCategoryQuestions(gameCode, categoryId)` - Load category questions

#### UPDATE Operations
**Automatic Updates:**
- `IsUsed` flag set when question is selected
- Usage tracked per game room

**SignalR Hub:**
- `SubmitAnswer(gameCode, answerIndex)` - Marks question as used

#### DELETE Operations
**Not applicable** - Questions are static reference data

---

## 6. Answer Entity

### Properties
| Property | Type | Description | Constraints |
|----------|------|-------------|-------------|
| `Id` | int | Unique identifier | Primary Key, Auto-increment |
| `Text` | string | Answer text | Required |
| `IsCorrect` | bool | Correct answer flag | Default: false |

### CRUD Operations

#### CREATE Operations
**Static Data:**
- Pre-populated with questions
- No dynamic creation

#### READ Operations
**Embedded in:**
- `QuestionDto` responses
- `QuestionSelected` events

#### UPDATE Operations
**Not applicable** - Answers are static reference data

#### DELETE Operations
**Not applicable** - Answers are static reference data

---

## Service Layer Operations

### GameService
- **GameRoom CRUD:** Create, join, leave, status updates
- **Player Management:** Join, leave, score updates
- **Game Flow:** Start game, category selection

### GameStateService
- **Game State Management:** Phase transitions, turn management
- **Player Actions:** Answer processing, timeout handling
- **Game End:** End detection, winner calculation

### PlayerService
- **Player Operations:** Connection management, score updates
- **Status Tracking:** Active/disconnected status

### QuestionService
- **Question Management:** Retrieval, usage tracking
- **Category Operations:** Category listing, question filtering

### ValidationService
- **Input Validation:** Game creation, joining, starting
- **Business Rules:** Player limits, category requirements

### TimerService
- **Timer Management:** Question selection, answer timers
- **Synchronization:** Server-side timer coordination

---

## SignalR Events

### Game Events
- `GameJoined` - Player joins game
- `GameRoomUpdated` - Game room state changes
- `GameStarted` - Game begins
- `GameEnded` - Game concludes

### Player Events
- `PlayerJoined` - New player joins
- `PlayerDisconnected` - Player leaves
- `PlayerAnswered` - Player submits answer
- `PlayerReconnected` - Player reconnects

### Game State Events
- `TurnStarted` - New turn begins
- `QuestionSelected` - Question chosen
- `QuestionEnded` - Question concludes
- `NextPlayerTurn` - Next player's turn
- `TimerStarted` - Timer begins
- `TimerUpdate` - Timer countdown
- `TimerExpired` - Timer ends

---

## Database Schema Recommendations

### Primary Keys
- **GameRoom:** `Id` (GUID)
- **Player:** `Id` (GUID)
- **Category:** `Id` (int, auto-increment)
- **QuestionCard:** `Id` (int, auto-increment)
- **Answer:** `Id` (int, auto-increment)

### Foreign Keys
- `GameRoom.CreatorId` → `Player.Id`
- `Player.GameRoomId` → `GameRoom.Id`
- `QuestionCard.CategoryId` → `Category.Id`
- `Answer.QuestionCardId` → `QuestionCard.Id`

### Indexes
- `GameRoom.Code` (Unique)
- `Player.GameRoomId`
- `Player.ConnectionId`
- `QuestionCard.CategoryId`
- `GameRoom.Status`
- `GameRoom.CreatedAt`

### Constraints
- `GameRoom.MaxPlayers` (2-4)
- `QuestionCard.CorrectAnswerIndex` (0-3)
- `Player.Name` (Unique per game room)
- `GameRoom.Code` (6 characters, alphanumeric)

---

## API Response Formats

### GameRoomDto
```json
{
  "code": "ABC123",
  "name": "Game Room",
  "creatorId": "player-guid",
  "players": [...],
  "status": "Waiting",
  "selectedCategories": [1, 2, 3],
  "currentTurn": 0,
  "createdAt": "2024-01-01T00:00:00Z",
  "currentPlayerId": "player-guid",
  "currentPhase": "SelectingQuestion",
  "maxPlayers": 4,
  "isPublic": true
}
```

### PlayerDto
```json
{
  "id": "player-guid",
  "name": "Player Name",
  "score": 100,
  "isCreator": false,
  "joinOrder": 1,
  "status": "Active"
}
```

### CategoryDto
```json
{
  "id": 1,
  "name": "Science",
  "description": "Science questions",
  "questionCount": 50
}
```

### QuestionDto
```json
{
  "id": 1,
  "categoryId": 1,
  "question": "What is the capital of France?",
  "answers": [
    {"index": 0, "text": "London"},
    {"index": 1, "text": "Paris"},
    {"index": 2, "text": "Berlin"},
    {"index": 3, "text": "Madrid"}
  ],
  "points": 100,
  "isUsed": false
}
```

---

## Error Handling

### Common Error Responses
```json
{
  "error": "Error message description"
}
```

### Validation Errors
```json
{
  "error": "Cannot join game: Game is full"
}
```

### HTTP Status Codes
- `200` - Success
- `400` - Bad Request (validation errors)
- `404` - Not Found (game/category not found)
- `500` - Internal Server Error

---

## Real-time Communication

### SignalR Connection Management
- **Connection:** Automatic reconnection with exponential backoff
- **Groups:** Players grouped by game room
- **Events:** Server-to-client real-time updates
- **State:** Client-side state persistence for reconnection

### Event Flow
1. **Game Creation** → `GameJoined` event
2. **Player Join** → `PlayerJoined` + `GameRoomUpdated` events
3. **Game Start** → `GameStarted` + `TurnStarted` events
4. **Question Selection** → `QuestionSelected` + `TimerStarted` events
5. **Answer Submission** → `PlayerAnswered` + `TimerUpdate` events
6. **Question End** → `QuestionEnded` + `GameRoomUpdated` events
7. **Game End** → `GameEnded` event

---

This documentation provides a complete overview of the database entities, their relationships, and all CRUD operations supported by the Rock Rivals trivia game system.
