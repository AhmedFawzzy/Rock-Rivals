# Rock Rivals - SignalR Events API Documentation

This document provides comprehensive documentation for all SignalR events and methods available in the Rock Rivals GameHub.

## Table of Contents
1. [Connection Events](#connection-events)
2. [Game Lifecycle Events](#game-lifecycle-events)
3. [Player Events](#player-events)
4. [Gameplay Events](#gameplay-events)
5. [Timer Events](#timer-events)
6. [Error Events](#error-events)
7. [Client-to-Server Methods](#client-to-server-methods)

---

## Connection Events

### Connection State Changes
The SignalR connection automatically handles reconnection. Connection state changes are managed internally by SignalR's automatic reconnection feature.

**Note:** Implement connection state monitoring to show reconnection status to users.

---

## Game Lifecycle Events

### `GameCreated`
**Triggered:** When a player successfully creates a new game (via `CreateGame` or `CreateGameWithCategories`)

**Payload:**
```json
{
  "GameCode": "string (game code)",
  "Player": {
    "Id": "string (UUID)",
    "Name": "string",
    "Score": "number (integer)",
    "IsCreator": "boolean",
    "JoinOrder": "number (integer, 0-based)",
    "Status": "number (0=Waiting, 1=Active, 2=Disconnected)",
    "GameRoomId": "string",
    "UserId": "string (optional, UUID)"
  },
  "GameRoom": {
    "Code": "string",
    "Name": "string",
    "CreatorId": "string (UUID)",
    "Players": "array of Player objects",
    "Status": "number (0=Waiting, 1=InProgress, 2=Ended)",
    "SelectedCategories": "array of Category objects",
    "CurrentTurn": "number (integer)",
    "CreatedAt": "ISO 8601 datetime string",
    "CurrentPlayerId": "string (optional, UUID)",
    "CurrentPhase": "number (0=SelectingQuestion, 1=AnsweringQuestion)",
    "MaxPlayers": "number (integer, 2-4)",
    "IsPublic": "boolean"
  }
}
```

**Implementation Notes:**
- Navigate to game lobby screen
- Display game room information with selected categories
- Show list of waiting players
- Store game code and player information for future reference

---

### `GameJoined`
**Triggered:** When a player successfully joins a game

**Payload:**
```json
{
  "Player": {
    "Id": "string (UUID)",
    "Name": "string",
    "Score": "number (integer)",
    "IsCreator": "boolean",
    "JoinOrder": "number (integer)",
    "Status": "number (0=Waiting, 1=Active, 2=Disconnected)",
    "GameRoomId": "string",
    "UserId": "string (optional, UUID)"
  },
  "GameRoom": {
    "Code": "string",
    "Name": "string",
    "CreatorId": "string (UUID)",
    "Players": "array of Player objects",
    "Status": "number (0=Waiting, 1=InProgress, 2=Ended)",
    "SelectedCategories": "array of Category objects",
    "CurrentTurn": "number (integer)",
    "CreatedAt": "ISO 8601 datetime string",
    "CurrentPlayerId": "string (optional, UUID)",
    "CurrentPhase": "number (0=SelectingQuestion, 1=AnsweringQuestion)",
    "MaxPlayers": "number (integer)",
    "IsPublic": "boolean"
  },
  "CurrentPhase": "string (optional, only if game is in progress)",
  "ActiveQuestion": {
    "Id": "number (integer)",
    "CategoryId": "number (integer)",
    "Question": "string",
    "Answers": "array of Answer objects",
    "CorrectAnswerIndex": "number (integer, 0-based)",
    "Points": "number (integer)",
    "IsUsed": "boolean"
  },
  "GameEndResults": {
    "GameCode": "string",
    "GameName": "string",
    "FinalScores": "array of PlayerScore objects",
    "Winners": "array of PlayerScore objects",
    "TotalQuestions": "number (integer)",
    "GameDuration": "TimeSpan string",
    "EndedAt": "ISO 8601 datetime string"
  }
}
```

**PlayerScore Object (in GameEndResults):**
```json
{
  "Rank": "number (integer)",
  "PlayerId": "string (UUID)",
  "PlayerName": "string",
  "Score": "number (integer)",
  "IsCreator": "boolean"
}
```

**Implementation Notes:**
- Update UI with current game state
- If `CurrentPhase` exists, display the appropriate game phase UI
- If `ActiveQuestion` exists, display the active question and answers
- If `GameEndResults` exists, show the game end screen with final scores

---

### `GameStarted`
**Triggered:** When the game starts (after all players join and auto-start timer expires, or manual start)

**Payload:**
```json
{
  "GameRoom": {
    "Code": "string",
    "Name": "string",
    "CreatorId": "string (UUID)",
    "Players": "array of Player objects",
    "Status": "number (1=InProgress)",
    "SelectedCategories": "array of Category objects",
    "CurrentTurn": "number (integer)",
    "CreatedAt": "ISO 8601 datetime string",
    "CurrentPlayerId": "string (UUID)",
    "CurrentPhase": "number (0=SelectingQuestion, 1=AnsweringQuestion)",
    "MaxPlayers": "number (integer)",
    "IsPublic": "boolean"
  },
  "CurrentPlayer": {
    "Id": "string (UUID)",
    "Name": "string",
    "Score": "number (integer)",
    "IsCreator": "boolean",
    "JoinOrder": "number (integer)",
    "Status": "number (1=Active)",
    "GameRoomId": "string",
    "UserId": "string (optional, UUID)"
  },
  "CategoriesWithQuestions": [
    {
      "Id": "number (integer)",
      "Name": "string",
      "Description": "string",
      "Image": "string (URL)",
      "QuestionCount": "number (integer)",
      "Questions": [
        {
          "Id": "number (integer)",
          "CategoryId": "number (integer)",
          "Question": "string",
          "Answers": "array of Answer objects",
          "CorrectAnswerIndex": "number (integer, 0-based)",
          "Points": "number (integer)",
          "IsUsed": "boolean"
        }
      ]
    }
  ]
}
```

**Implementation Notes:**
- Hide waiting/lobby screen
- Show game board/play area
- Display available categories with questions
- Wait for `TurnStarted` event to begin gameplay
- Update game room state to "InProgress"

---

### `GameEnded`
**Triggered:** When the game ends (all questions used up)

**Payload:**
```json
{
  "GameCode": "string",
  "GameName": "string",
  "FinalScores": [
    {
      "Rank": "number (integer)",
      "PlayerId": "string (UUID)",
      "PlayerName": "string",
      "Score": "number (integer)",
      "IsCreator": "boolean"
    }
  ],
  "Winners": "array of PlayerScore objects (same structure as FinalScores)",
  "TotalQuestions": "number (integer)",
  "GameDuration": "TimeSpan string",
  "EndedAt": "ISO 8601 datetime string"
}
```

**Implementation Notes:**
- Display final scores for all players
- Highlight winners (players with highest score)
- Show game statistics (total questions, duration, etc.)
- Provide option to return to lobby or create new game

---

### `GameCancelled`
**Triggered:** When the game creator cancels the game (only in Waiting status)

**Payload:**
```json
{
  "GameCode": "string",
  "GameName": "string",
  "CancelledBy": "string (creator's name)",
  "Reason": "string (e.g., 'Game cancelled by creator')",
  "Timestamp": "ISO 8601 datetime string"
}
```

**Implementation Notes:**
- Display cancellation message to user
- Return to lobby/home screen
- Clear all game state and timers
- Remove game from active games list

---

### `GameLeft`
**Triggered:** When the current player successfully leaves the game

**Payload:** `string` (message)

**Implementation Notes:**
- Clear all game state
- Return to lobby/home screen
- Reset UI to initial state
- Stop all active timers

---

### `AutoStartTimerStarted`
**Triggered:** When all players have joined the game (Players.Count == MaxPlayers)

**Payload:**
```json
{
  "Duration": "number (integer, seconds, from database)",
  "GameCode": "string"
}
```

**Implementation Notes:**
- Subscribe to `AutoStartTimerUpdated` event to receive countdown updates
- Display countdown to user: "Game starting in X seconds..."
- When timer reaches 0, automatically call `StartGame(gameCode)` method
- The first client whose timer expires will successfully start the game
- Other clients will receive `GameStarted` event and should stop their timers

**Important:** 
- Each client starts their own local timer
- When a client's timer expires, it automatically calls `StartGame(gameCode)` method
- The first client to call `StartGame` successfully starts the game
- All other clients receive `GameStarted` event and their timers are stopped

---

## Player Events

### `PlayerJoined`
**Triggered:** When a new player joins the game (sent to all players in the game)

**Payload:** `Player` object

**Implementation Notes:**
- Add player to the player list
- Update player count display
- Show join notification to user
- Update game room state

---

### `PlayerReconnected`
**Triggered:** When a player reconnects to the game after disconnection

**Payload:** `Player` object

**Implementation Notes:**
- Update player status in the player list
- Show reconnection notification
- Refresh player list display
- Update connection indicators

---

### `PlayerLeft`
**Triggered:** When a player voluntarily leaves the game

**Payload:** `Player` object (but event handler receives `playerId: string`)

**Implementation Notes:**
- Remove player from player list UI
- Update player count display
- Show leave notification to user
- Refresh game room state

---

### `PlayerDisconnected`
**Triggered:** When a player's connection is lost (network issue, browser closed, etc.)

**Payload:** `Player` object (but event handler receives `playerId: string`)

**Implementation Notes:**
- Mark player as disconnected in UI
- Update player status indicator
- Show disconnection notification
- Update player list display

---

### `GameRoomUpdated`
**Triggered:** When the game room state changes (player joins/leaves, scores update, etc.)

**Payload:**
```json
{
  "GameRoom": "GameRoom object (see Data Type Definitions)",
  "CurrentPlayer": "Player object (optional, see Data Type Definitions)",
  "CategoriesWithQuestions": "array of Category objects with Questions (see Data Type Definitions)"
}
```

**Implementation Notes:**
- Update all game room displays with new state
- Refresh player list with updated information
- Update player scores
- Refresh categories display
- Update current player indicator if provided

---

## Gameplay Events

### `TurnStarted`
**Triggered:** When a new turn begins (player needs to select a question)

**Payload:**
```json
{
  "CurrentPlayerId": "string (UUID)",
  "TimeLimit": "number (integer, seconds, same as Duration)",
  "Duration": "number (integer, seconds, for client timer)",
  "Phase": "string (e.g., 'SelectingQuestion')",
  "PlayerContinues": "boolean (true if same player continues after correct answer)",
  "ContinuingPlayerName": "string (optional, player name if PlayerContinues is true)"
}
```

**Implementation Notes:**
- Display whose turn it is to select a question
- If `CurrentPlayerId` matches the current user, show category selection UI
- Start a local countdown timer with the provided `Duration` (in seconds)
- Display countdown to user
- When timer reaches 0, call `NotifyPlayerTimeout(gameCode)` method
- If `PlayerContinues` is true, show message that the same player continues

**Timer Handling:**
- Client starts a local countdown timer with `duration` seconds
- Display countdown to user
- When timer reaches 0, call `NotifyPlayerTimeout(gameCode)` method
- Server will handle the timeout and advance to next player

---

### `QuestionSelected`
**Triggered:** When the current player selects a question

**Payload:**
```json
{
  "Id": "number (integer)",
  "CategoryId": "number (integer)",
  "Question": "string",
  "Answers": [
    {
      "Id": "number (integer)",
      "Text": "string",
      "IsCorrect": "boolean"
    }
  ],
  "CorrectAnswerIndex": "number (integer, 0-based)",
  "Points": "number (integer)",
  "IsUsed": "boolean",
  "Duration": "number (integer, seconds, for first player to answer)",
  "CurrentPlayerId": "string (UUID, player who should answer first)"
}
```

**Implementation Notes:**
- Display the question text
- Show all answer options
- If `CurrentPlayerId` matches the current user, enable answer selection buttons
- Start a local countdown timer with `Duration` (in seconds)
- Display countdown to user
- When timer reaches 0, call `NotifyPlayerTimeout(gameCode)` method
- Disable answer buttons for other players

**Important:**
- Only the player whose ID matches `CurrentPlayerId` can answer initially
- After they answer (or timeout), the next player gets a turn
- Each player gets their own timer when it's their turn to answer

---

### `NextPlayerTurn`
**Triggered:** When it's the next player's turn to answer the question

**Payload:**
```json
{
  "PlayerId": "string (UUID)",
  "PlayerName": "string",
  "TimeLimit": "number (integer, seconds, same as Duration)",
  "Duration": "number (integer, seconds, for client timer)",
  "Reason": "string (optional, e.g., 'Previous player timed out')"
}
```

**Implementation Notes:**
- Display whose turn it is to answer the question
- If `PlayerId` matches the current user, enable answer selection buttons
- Start a local countdown timer with `TimeLimit` (in seconds)
- Display countdown to user
- When timer reaches 0, call `NotifyPlayerTimeout(gameCode)` method
- Disable answer buttons for other players

---

### `PlayerAnswered`
**Triggered:** When any player submits an answer

**Payload:**
```json
{
  "PlayerId": "string (UUID)",
  "PlayerName": "string",
  "IsCorrect": "boolean",
  "Message": "string (e.g., 'John answered correctly! ✓ (+100 points)' or 'John answered incorrectly ✗')",
  "NextPlayerId": "string (optional, UUID, next player to answer if any)",
  "NextPlayerName": "string (optional, next player name if any)"
}
```

**Implementation Notes:**
- Display answer result (correct/incorrect)
- Update player's score if `IsCorrect` is true
- Show the message to all players
- If `NextPlayerId` exists, wait for `NextPlayerTurn` event
- If `NextPlayerId` is null, wait for `QuestionEnded` event
- Stop the answer timer for the current player

---

### `CorrectAnswerRevealed`
**Triggered:** When a player answers correctly (reveals the correct answer to all players)

**Payload:**
```json
{
  "Question": "string",
  "CorrectAnswerIndex": "number (integer, 0-based)",
  "CorrectAnswer": "string",
  "CorrectPlayerName": "string",
  "Points": "number (integer)"
}
```

**Implementation Notes:**
- Highlight the correct answer option
- Display who answered correctly (`CorrectPlayerName`)
- Show points earned (`Points`)
- Wait for `QuestionEnded` event to show full results

---

### `QuestionEnded`
**Triggered:** When a question round ends (all players answered or question completed)

**Payload:**
```json
{
  "Question": "string",
  "CorrectAnswerIndex": "number (integer, 0-based)",
  "CorrectAnswer": "string",
  "PlayerAnswers": [
    {
      "PlayerId": "string (UUID)",
      "PlayerName": "string",
      "AnswerIndex": "number (integer, 0-based, -1 if no answer)",
      "AnswerText": "string",
      "IsCorrect": "boolean"
    }
  ],
  "UpdatedScores": [
    {
      "PlayerId": "string (UUID)",
      "PlayerName": "string",
      "Score": "number (integer)"
    }
  ],
  "NoOneAnsweredCorrectly": "boolean",
  "PlayerContinues": "boolean (true if correct answer, same player continues)",
  "ContinuingPlayerName": "string (optional, player name if PlayerContinues is true)"
}
```

**Implementation Notes:**
- Display all player answers
- Highlight correct and incorrect answers
- Update all player scores from `UpdatedScores`
- If `PlayerContinues` is true, show message that the same player continues
- If `PlayerContinues` is false, wait for `TurnStarted` event for next player
- Stop all active timers

---

### `TurnReorganized`
**Triggered:** When a player disconnects during their turn and the turn is reassigned

**Payload:**
```json
{
  "PreviousPlayerId": "string (UUID)",
  "PreviousPlayerName": "string",
  "NewPlayerId": "string (UUID)",
  "NewPlayerName": "string",
  "Reason": "string (e.g., 'Player disconnected during answering')",
  "TimeLimit": "number (integer, seconds, duration for new player)"
}
```

**Implementation Notes:**
- Display turn reorganization notification with reason
- Update current player display
- If `NewPlayerId` matches the current user, enable answer buttons
- Start timer for the new player with `TimeLimit` duration

---

### `QuestionRepeated`
**Triggered:** When a question is repeated (if all questions in a category are used)

**Payload:**
```json
{
  "QuestionId": "number (integer)",
  "Question": "string",
  "Answers": "array of Answer objects",
  "CurrentPlayerId": "string (UUID)",
  "PlayerName": "string",
  "RepeatCount": "number (integer, how many times this question has been repeated)"
}
```

**Implementation Notes:**
- Display notification that question is being repeated
- Show the question again with same answers
- Display repeat count to user
- Note: This event is rare and only occurs when all questions in a category have been used

---

### `CategoriesSelected`
**Triggered:** When categories are selected for the game

**Payload:** `Array<Category>`

**Category Object:**
```json
{
  "Id": "number (integer)",
  "Name": "string",
  "Description": "string",
  "ImageFileName": "string (URL path)",
  "ImageUrl": "string (full URL to category image)"
}
```

**Implementation Notes:**
- Display all selected categories
- Show category images using `ImageUrl`
- Update game room display
- Enable category selection if needed

---

### `CategoryQuestionsLoaded`
**Triggered:** When questions for a specific category are loaded (via `LoadCategoryQuestions`)

**Payload:** `Array<Question>`

**Question Object:**
```json
{
  "Id": "number (integer)",
  "CategoryId": "number (integer)",
  "Question": "string",
  "Answers": [
    {
      "Id": "number (integer)",
      "Text": "string"
    }
  ],
  "Points": "number (integer)",
  "IsUsed": "boolean"
}
```

**Implementation Notes:**
- Display all questions for the selected category
- Indicate which questions are used (`IsUsed: true`) and unused (`IsUsed: false`)
- Allow current player to select an unused question
- Display question points value

---

### `PhaseChanged`
**Triggered:** When the game phase changes (internal state change)

**Payload:**
```json
{
  "OldPhase": "string",
  "NewPhase": "string",
  "GameCode": "string"
}
```

**Implementation Notes:**
- Update UI to reflect the phase change
- This event is primarily for debugging and logging purposes
- Use it to track game state transitions

---

## Timer Events

### `TimerCancelled`
**Triggered:** When a specific timer is cancelled (e.g., player answered before timeout)

**Payload:**
```json
{
  "Type": "string ('QuestionSelection' or 'Answer')",
  "PlayerId": "string (UUID, player whose timer was cancelled)"
}
```

**Implementation Notes:**
- Stop the local timer for the specified `Type` and `PlayerId`
- Clear countdown display
- Update UI to reflect timer cancellation
- Types: "QuestionSelection" or "Answer"

---

### `AllTimersCancelled`
**Triggered:** When all timers should be cancelled (e.g., question ended, game state change)

**Payload:** None

**Implementation Notes:**
- Stop all active local timers
- Clear all countdown displays
- Reset timer state
- This event is sent when game state changes significantly (question ended, game started, etc.)

---

### `PlayerTimedOut`
**Triggered:** When a player times out (server-side notification)

**Payload:**
```json
{
  "PlayerId": "string (UUID)",
  "Type": "string ('QuestionSelection' or 'Answer')",
  "Message": "string (e.g., 'Player timed out during question selection')"
}
```

**Implementation Notes:**
- Display timeout notification with the message
- Update UI to indicate the player timed out
- Wait for the next event: `TurnStarted`, `NextPlayerTurn`, or `QuestionEnded`
- This is a notification event - actual timeout handling is done client-side

**Note:** This is a notification event. The actual timeout handling is done client-side by calling `NotifyPlayerTimeoutAsync` when the local timer expires.

---

## Error Events

### `Error`
**Triggered:** When an error occurs (validation failure, game not found, etc.)

**Payload:** `string` (error message)

**Implementation Notes:**
- Display error message to user in a user-friendly format
- Log error for debugging purposes
- Handle error appropriately based on context (e.g., return to lobby, show retry option)
- Common errors include validation failures, game not found, connection issues

**Common Error Messages:**
- "Game is not available for joining. It may be full, already started, or the creator has disconnected."
- "Cannot join game: [validation error]"
- "Failed to create game: [error]"
- "Player not found"
- "Game not found"
- "Cannot start game: [validation error]"
- "Answer submitted too late. Time has expired."

---

## Client-to-Server Methods

### Connection Methods

#### `CreateGame(creatorName, gameName?, maxPlayers?, isPublic?)`
Creates a new game without categories.

**Parameters:**
- `creatorName: string` - Name of the game creator
- `gameName: string` - Optional game name (default: "")
- `maxPlayers: number` - Maximum players (default: 4, range: 2-4)
- `isPublic: boolean` - Whether game is public (default: true)

**Response:** `GameCreated` event

---

#### `CreateGameWithCategories(creatorName, categoryIds, gameName?, maxPlayers?, isPublic?)`
Creates a new game with pre-selected categories.

**Parameters:**
- `creatorName: string` - Name of the game creator
- `categoryIds: number[]` - Array of category IDs (3-6 categories required)
- `gameName: string` - Optional game name (default: "")
- `maxPlayers: number` - Maximum players (default: 4, range: 2-4)
- `isPublic: boolean` - Whether game is public (default: true)

**Response:** `GameCreated` event

---

#### `JoinGame(gameCode, playerName)`
Joins an existing game.

**Parameters:**
- `gameCode: string` - Game code to join
- `playerName: string` - Player's name

**Response:** `GameJoined` event

**Note:** If all players have joined, `AutoStartTimerStarted` event will also be sent.

---

#### `LeaveGame(gameCode)`
Leaves the current game.

**Parameters:**
- `gameCode: string` - Game code

**Response:** `GameLeft` event

---

### Game Flow Methods

#### `StartGame(gameCode)`
Starts the game (can be called by any player when all players have joined, or by creator before all players join).

**Parameters:**
- `gameCode: string` - Game code

**Response:** `GameStarted` event

**Note:** When auto-start timer expires, clients automatically call this method. The first client to call it successfully starts the game.

---

#### `SelectCategories(gameCode, categoryIds)`
Selects categories for the game (if not selected during creation).

**Parameters:**
- `gameCode: string` - Game code
- `categoryIds: number[]` - Array of category IDs (3-6 categories required)

**Response:** `CategoriesSelected` event

---

#### `SelectQuestion(gameCode, questionId)`
Selects a question from a category (current player's turn).

**Parameters:**
- `gameCode: string` - Game code
- `questionId: number` - Question ID to select

**Response:** `QuestionSelected` event

**Note:** Only the current player (whose turn it is) can select a question.

---

#### `SubmitAnswer(gameCode, answerIndex)`
Submits an answer to the current question.

**Parameters:**
- `gameCode: string` - Game code
- `answerIndex: number` - Index of the selected answer (0-based)

**Response:** `PlayerAnswered` event, then `CorrectAnswerRevealed` (if correct), then `QuestionEnded`

**Note:** Only the current answering player can submit an answer. Must be submitted within the timer duration.

---

#### `NotifyPlayerTimeout(gameCode)`
Notifies the server that the local timer has expired.

**Parameters:**
- `gameCode: string` - Game code

**Response:** Server handles timeout and sends appropriate events (`PlayerTimedOut`, `TurnStarted`, `NextPlayerTurn`, or `QuestionEnded`)

**Important:** 
- Call this when your local countdown timer reaches 0
- Server will determine the timeout type (QuestionSelection or Answer) based on game state
- Server will handle the timeout and advance the game appropriately

---

#### `LoadCategoryQuestions(gameCode, categoryId)`
Loads questions for a specific category.

**Parameters:**
- `gameCode: string` - Game code
- `categoryId: number` - Category ID

**Response:** `CategoryQuestionsLoaded` event

---

#### `CancelGame(gameCode)`
Cancels the game (creator only, game must be in Waiting status).

**Parameters:**
- `gameCode: string` - Game code

**Response:** `GameCancelled` event (sent to all players)

---

## Timer Implementation Guide

### Auto-Start Timer
When `AutoStartTimerStarted` event is received:
1. Start a local countdown timer with the provided `Duration` (in seconds)
2. Display countdown to user (e.g., "Game starting in X seconds...")
3. Listen for `AutoStartTimerUpdated` event to receive countdown updates
4. When timer reaches 0, automatically call `StartGame(gameCode)` method
5. The first client whose timer expires will successfully start the game
6. Other clients will receive `GameStarted` event and should stop their timers

### Question Selection Timer
When `TurnStarted` event is received:
1. If `CurrentPlayerId` matches the current user, show category selection UI
2. Start a local countdown timer with the provided `Duration` (in seconds)
3. Display countdown to user
4. When timer reaches 0, call `NotifyPlayerTimeout(gameCode)` method
5. Server will handle timeout and advance to next player

### Answer Timer
When `QuestionSelected` or `NextPlayerTurn` event is received:
1. If `CurrentPlayerId` (or `PlayerId`) matches the current user, enable answer selection buttons
2. Start a local countdown timer with the provided `Duration` (in seconds)
3. Display countdown to user
4. When timer reaches 0, call `NotifyPlayerTimeout(gameCode)` method
5. Server will handle timeout and move to next player or end question

### Timer Cancellation
- When `TimerCancelled` event is received, stop the specific timer for the given `Type` and `PlayerId`
- When `AllTimersCancelled` event is received, stop all active timers
- Always stop timers when receiving `GameStarted`, `QuestionEnded`, or `GameEnded` events
- Stop timers when receiving `TimerCancelled` event for the specific timer type

---

## Best Practices

1. **Always handle errors:** Listen for `Error` event and display user-friendly messages to users
2. **Update UI reactively:** Use events to update UI state, avoid polling the server
3. **Handle disconnections:** SignalR handles reconnection automatically, but show a "Reconnecting..." message to users
4. **Timer synchronization:** Always use the `Duration` value provided by the server in events, never hardcode timer durations
5. **State management:** Keep local application state synchronized with server events
6. **Race conditions:** Multiple clients may call `StartGame` when auto-start timer expires - the server handles this gracefully, so don't worry about duplicate calls
7. **Validation:** The server validates all actions - trust and display the server's responses
8. **Event ordering:** Events may arrive in different orders - handle events idempotently when possible
9. **Connection state:** Monitor connection state and handle reconnection scenarios appropriately
10. **Timer cleanup:** Always clean up timers when components unmount or game state changes

---

## Event Flow Examples

### Game Creation Flow
1. Client calls `CreateGameWithCategories()` method
2. Server sends `GameCreated` event
3. Client navigates to game lobby screen
4. Other players join → Server sends `PlayerJoined` events
5. When all players join → Server sends `AutoStartTimerStarted` event
6. Timer expires → Client automatically calls `StartGame(gameCode)` method
7. Server sends `GameStarted` event
8. Server sends `TurnStarted` event (first player's turn)

### Question Selection Flow
1. Server sends `TurnStarted` event
2. Current player selects category → Client calls `LoadCategoryQuestions()` method
3. Server sends `CategoryQuestionsLoaded` event
4. Current player selects question → Client calls `SelectQuestion()` method
5. Server sends `QuestionSelected` event
6. First player answers → Client calls `SubmitAnswer()` method
7. Server sends `PlayerAnswered` event
8. If correct → Server sends `CorrectAnswerRevealed` event
9. Server sends `NextPlayerTurn` or `QuestionEnded` event

### Answer Flow
1. Server sends `QuestionSelected` or `NextPlayerTurn` event
2. Current player starts local countdown timer
3. Current player submits answer → Client calls `SubmitAnswer()` method
4. Server sends `TimerCancelled` event
5. Server sends `PlayerAnswered` event
6. If correct → Server sends `CorrectAnswerRevealed` event
7. Server sends `QuestionEnded` event
8. Server sends `TurnStarted` event (next turn)

---

## Data Type Definitions

### Player Object
```json
{
  "Id": "string (UUID)",
  "Name": "string",
  "Score": "number (integer)",
  "IsCreator": "boolean",
  "JoinOrder": "number (integer, 0-based)",
  "Status": "number (0=Waiting, 1=Active, 2=Disconnected)",
  "GameRoomId": "string",
  "UserId": "string (optional, UUID)"
}
```

### GameRoom Object
```json
{
  "Code": "string",
  "Name": "string",
  "CreatorId": "string (UUID)",
  "Players": "array of Player objects",
  "Status": "number (0=Waiting, 1=InProgress, 2=Ended)",
  "SelectedCategories": "array of Category objects",
  "CurrentTurn": "number (integer)",
  "CreatedAt": "ISO 8601 datetime string",
  "CurrentPlayerId": "string (optional, UUID)",
  "CurrentPhase": "number (0=SelectingQuestion, 1=AnsweringQuestion)",
  "MaxPlayers": "number (integer, 2-4)",
  "IsPublic": "boolean"
}
```

### Category Object
```json
{
  "Id": "number (integer)",
  "Name": "string",
  "Description": "string",
  "ImageFileName": "string (URL path)",
  "ImageUrl": "string (full URL)",
  "QuestionCount": "number (integer, optional)"
}
```

### Question Object
```json
{
  "Id": "number (integer)",
  "CategoryId": "number (integer)",
  "Question": "string (or QuestionText)",
  "Answers": "array of Answer objects",
  "CorrectAnswerIndex": "number (integer, 0-based)",
  "Points": "number (integer)",
  "IsUsed": "boolean",
  "CurrentPlayerId": "string (optional, UUID)",
  "Duration": "number (integer, seconds, optional)"
}
```

### Answer Object
```json
{
  "Id": "number (integer)",
  "Text": "string",
  "IsCorrect": "boolean (optional, only in some contexts)"
}
```

---

## SignalR Hub Connection

### Hub URL
The SignalR hub is available at: `http://localhost:5157/gamehub` (development) or your production URL

### Authentication
The hub requires JWT authentication. Include the JWT token in the connection headers:
- Header: `Authorization`
- Value: `Bearer {your-jwt-token}`

### Connection Lifecycle
- Connect to the hub when the application starts
- Handle automatic reconnection (SignalR handles this automatically)
- Disconnect when the application closes or user logs out

### Event Subscription
Subscribe to events using your SignalR client library's event handling mechanism. All events listed in this document are sent from the server to connected clients.

### Method Invocation
Call server methods using your SignalR client library's method invocation mechanism. All methods listed in the "Client-to-Server Methods" section can be called by clients.

---

## Support

For backend implementation details, refer to:
- `Rock Rivals BackEnd/Hubs/GameHub.cs` - Hub methods and event definitions
- `Rock Rivals BackEnd/Services/GameStateService.cs` - Game state management and event triggers

For reference implementations, see:
- `Rock Rivals Client/Services/GameHubService.cs` - Example SignalR client implementation
- `Rock Rivals Client/Components/GamePlay.razor` - Example game UI component

