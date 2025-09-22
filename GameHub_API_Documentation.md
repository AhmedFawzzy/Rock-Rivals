# Rock Rivals GameHub API Documentation

## Base URL
**SignalR Hub URL:** `https://www.rockrivals.app/gamehub`

## Overview
The GameHub provides real-time communication for the Rock Rivals multiplayer trivia game. It handles game creation, player management, question flow, and real-time updates.

## Connection Management

### OnConnectedAsync()
**Type:** Override Method  
**Description:** Called when a client connects to the hub  
**Parameters:** None  
**Returns:** Task  
**Events Sent:** None  

### OnDisconnectedAsync(Exception? exception)
**Type:** Override Method  
**Description:** Called when a client disconnects from the hub  
**Parameters:** 
- `exception` (Exception?, optional): The exception that caused the disconnection  
**Returns:** Task  
**Events Sent:** None  
**Internal Actions:** 
- Logs disconnection details
- Handles player disconnection cleanup
- Updates game state if player was in an active game

### JoinGameGroup(string gameCode, string playerId)
**Type:** Public Method  
**Description:** Adds a player to a game group for real-time updates  
**Parameters:** 
- `gameCode` (string): The unique game code
- `playerId` (string): The player's unique identifier  
**Returns:** Task  
**Events Sent:** 
- `PlayerReconnected` - Sent to all players in the game group

### LeaveGameGroup(string gameCode)
**Type:** Public Method  
**Description:** Removes a player from a game group  
**Parameters:** 
- `gameCode` (string): The unique game code  
**Returns:** Task  
**Events Sent:** None  

## Game Creation

### CreateGame(string creatorName, string gameName = "", int maxPlayers = 4, bool isPublic = true)
**Type:** Public Method  
**Description:** Creates a new game without predefined categories  
**Parameters:** 
- `creatorName` (string): Name of the game creator
- `gameName` (string, optional): Custom name for the game
- `maxPlayers` (int, optional): Maximum number of players (default: 4)
- `isPublic` (bool, optional): Whether the game is public (default: true)  
**Returns:** Task  
**Events Sent:** 
- `GameCreated` - Sent to the creator with game details
- `Error` - Sent if creation fails

### CreateGameWithCategories(string creatorName, int[] categoryIds, string gameName = "", int maxPlayers = 4, bool isPublic = true)
**Type:** Public Method  
**Description:** Creates a new game with predefined categories  
**Parameters:** 
- `creatorName` (string): Name of the game creator
- `categoryIds` (int[]): Array of category IDs to include in the game
- `gameName` (string, optional): Custom name for the game
- `maxPlayers` (int, optional): Maximum number of players (default: 4)
- `isPublic` (bool, optional): Whether the game is public (default: true)  
**Returns:** Task  
**Events Sent:** 
- `GameCreated` - Sent to the creator with game details
- `Error` - Sent if creation fails

## Game Joining

### JoinGame(string gameCode, string playerName)
**Type:** Public Method  
**Description:** Allows a player to join an existing game  
**Parameters:** 
- `gameCode` (string): The unique game code
- `playerName` (string): Name of the joining player  
**Returns:** Task  
**Events Sent:** 
- `PlayerJoined` - Sent to all players in the game
- `GameRoomUpdated` - Sent to all players with updated game state
- `GameJoined` - Sent to the joining player
- `TurnStarted` - Sent to rejoining player if game is in progress
- `QuestionSelected` - Sent to rejoining player if there's an active question
- `Error` - Sent if join fails

## Game Management

### SelectCategories(string gameCode, int[] categoryIds)
**Type:** Public Method  
**Description:** Selects categories for a game (if not predefined)  
**Parameters:** 
- `gameCode` (string): The unique game code
- `categoryIds` (int[]): Array of category IDs to select  
**Returns:** Task  
**Events Sent:** 
- `CategoriesSelected` - Sent to all players with category details including image URLs
- `Error` - Sent if selection fails

### StartGame(string gameCode)
**Type:** Public Method  
**Description:** Starts the game (only creator can start)  
**Parameters:** 
- `gameCode` (string): The unique game code  
**Returns:** Task  
**Events Sent:** 
- `GameStarted` - Sent to all players with game and current player details
- `Error` - Sent if start fails

### LeaveGame(string gameCode)
**Type:** Public Method  
**Description:** Allows a player to leave the game  
**Parameters:** 
- `gameCode` (string): The unique game code  
**Returns:** Task  
**Events Sent:** 
- `PlayerLeft` - Sent to all remaining players
- `GameRoomUpdated` - Sent to all remaining players with updated game state
- `GameLeft` - Sent to the leaving player
- `Error` - Sent if leave fails

## Question Flow

### SelectQuestion(string gameCode, int questionId)
**Type:** Public Method  
**Description:** Selects a question for the current turn  
**Parameters:** 
- `gameCode` (string): The unique game code
- `questionId` (int): The ID of the selected question  
**Returns:** Task  
**Events Sent:** 
- Various game state events managed by GameStateService
- `Error` - Sent if selection fails

### SubmitAnswer(string gameCode, int answerIndex)
**Type:** Public Method  
**Description:** Submits an answer for the current question  
**Parameters:** 
- `gameCode` (string): The unique game code
- `answerIndex` (int): The index of the selected answer (0-based)  
**Returns:** Task  
**Events Sent:** 
- Various game state events managed by GameStateService
- `Error` - Sent if submission fails

### LoadCategoryQuestions(string gameCode, int categoryId)
**Type:** Public Method  
**Description:** Loads all questions for a specific category  
**Parameters:** 
- `gameCode` (string): The unique game code
- `categoryId` (int): The ID of the category  
**Returns:** Task  
**Events Sent:** 
- `CategoryQuestionsLoaded` - Sent to the requesting player with question list
- `Error` - Sent if loading fails

## Timeout Management

### NotifyPlayerTimeout(string gameCode)
**Type:** Public Method  
**Description:** Notifies the server that a player has timed out  
**Parameters:** 
- `gameCode` (string): The unique game code  
**Returns:** Task  
**Events Sent:** 
- Various timeout handling events managed internally
- `Error` - Sent if notification fails

## Events Received by Clients

### Game Events
- **`GameCreated`** - Game successfully created
- **`GameJoined`** - Successfully joined a game
- **`GameStarted`** - Game has started
- **`GameEnded`** - Game has ended
- **`GameLeft`** - Successfully left a game

### Player Events
- **`PlayerJoined`** - A new player joined the game
- **`PlayerLeft`** - A player left the game
- **`PlayerReconnected`** - A player reconnected to the game
- **`PlayerDisconnected`** - A player disconnected from the game
- **`PlayerAnswered`** - A player submitted an answer
- **`PlayerTimedOut`** - A player timed out

### Game State Events
- **`GameRoomUpdated`** - Game room state has been updated
- **`TurnStarted`** - A new turn has started
- **`QuestionSelected`** - A question has been selected
- **`QuestionEnded`** - A question has ended
- **`NextPlayerTurn`** - It's the next player's turn
- **`TurnReorganized`** - Turn order has been reorganized

### Category Events
- **`CategoriesSelected`** - Categories have been selected for the game
- **`CategoryQuestionsLoaded`** - Questions for a category have been loaded

### Answer Events
- **`CorrectAnswerRevealed`** - The correct answer has been revealed

### Error Events
- **`Error`** - An error occurred

## Image URL Generation

The hub includes a private method `GetImageUrl(string? imageFileName)` that generates image URLs using the format:
```
https://www.rockrivals.app{imageFileName}
```

This is used for category images and other game assets.

## Authentication

All methods require JWT token authentication. The hub extracts user information from the JWT token claims:
- **User ID:** `ClaimTypes.NameIdentifier`
- **User Name:** `ClaimTypes.Name`, `"display_name"`, or `"name"`

## Error Handling

All public methods include comprehensive error handling and will send `Error` events to clients when failures occur. Error messages are descriptive and help with debugging.

## Logging

The hub includes extensive logging for:
- Connection/disconnection events
- Game state changes
- Player actions
- Error conditions
- Performance monitoring

## Dependencies

The GameHub depends on several services:
- `IGameService` - Core game logic
- `IPlayerService` - Player management
- `IQuestionService` - Question and category management
- `IValidationService` - Input validation
- `IGameStateService` - Game state management
- `ITimerService` - Timer management
- `InMemoryStorage` - In-memory data storage
- `IGameStateLogger` - Game state logging
- `IConfiguration` - Configuration management
- `ILogger<GameHub>` - Logging

## Usage Example

```javascript
// Connect to the hub
const connection = new signalR.HubConnectionBuilder()
    .withUrl("https://www.rockrivals.app/gamehub")
    .build();

// Start connection
await connection.start();

// Create a game with categories
await connection.invoke("CreateGameWithCategories", 
    "PlayerName", 
    [1, 2, 3], 
    "My Game", 
    4, 
    true
);

// Join a game
await connection.invoke("JoinGame", "ABC123", "PlayerName");

// Start the game
await connection.invoke("StartGame", "ABC123");

// Listen for events
connection.on("GameCreated", (data) => {
    console.log("Game created:", data);
});

connection.on("PlayerJoined", (player) => {
    console.log("Player joined:", player);
});
```

## Notes

- All string parameters are case-sensitive
- Game codes are typically 6 characters long
- Player names should be unique within a game
- Category IDs must exist in the system
- Answer indices are 0-based
- All timestamps are in UTC
- The hub automatically handles player disconnections and reconnections
- Game state is maintained in memory and synchronized across all connected clients
