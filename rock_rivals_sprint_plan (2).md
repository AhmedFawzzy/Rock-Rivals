# Rock Rivals - Turn Mode Development Sprint Plan

## Project Overview

**Objective:** Create a SignalR-based proof of concept for Rock Rivals Turn Mode to validate real-time multiplayer capabilities before implementing full database integration.

**Technology Stack:**
- .NET Core 8 Web API
- SignalR for real-time communication
- Blazor frontend (client choice)
- In-memory data storage (static data simulation)

## Project Structure

```
RockRivals/
├── RockRivals.Api/
│   ├── Controllers/
│   │   ├── GameController.cs
│   │   └── CategoryController.cs
│   ├── Hubs/
│   │   └── GameHub.cs
│   ├── Models/
│   │   ├── Game/
│   │   │   ├── GameRoom.cs
│   │   │   ├── Player.cs
│   │   │   ├── GameState.cs
│   │   │   └── TurnState.cs
│   │   ├── Questions/
│   │   │   ├── Category.cs
│   │   │   ├── QuestionCard.cs
│   │   │   └── Answer.cs
│   │   └── DTOs/
│   │       ├── GameRoomDto.cs
│   │       ├── PlayerDto.cs
│   │       └── QuestionDto.cs
│   ├── Services/
│   │   ├── Interfaces/
│   │   │   ├── IGameService.cs
│   │   │   ├── IQuestionService.cs
│   │   │   └── IPlayerService.cs
│   │   ├── GameService.cs
│   │   ├── QuestionService.cs
│   │   └── PlayerService.cs
│   ├── Data/
│   │   ├── StaticData/
│   │   │   ├── CategoriesData.cs
│   │   │   └── QuestionsData.cs
│   │   └── InMemoryStorage.cs
│   ├── Enums/
│   │   ├── GameMode.cs
│   │   ├── GameStatus.cs
│   │   └── PlayerStatus.cs
│   └── Program.cs
├── RockRivals.Client/ (Blazor)
│   ├── src/
│   │   ├── components/
│   │   ├── services/
│   │   └── hooks/
│   └── public/
└── README.md
```

## Sprint Breakdown (8 Sprints - 2 weeks total)

### Sprint 1: Project Foundation & Core Models (Day 1-2)

**Epic:** Project Setup and Domain Models

**User Stories:**
- As a developer, I need the project structure set up so I can start development
- As a developer, I need core domain models defined to represent game entities

**Tasks:**

**Task 1.1: Project Setup**
- **Function:** SetupProjectStructure()
- **Details:**
  - Create .NET Core 8 Web API project
  - Configure SignalR middleware
  - Set up CORS policy for client communication
  - Add necessary NuGet packages (SignalR, Newtonsoft.Json)
  - Configure dependency injection container

**Task 1.2: Core Models Implementation**
- **Function:** CreateGameModels()
- **Details:**
  ```csharp
  // Models to implement
  - GameRoom: Id, Code, CreatorId, Players[], Status, SelectedCategories[], CurrentTurn, CreatedAt
  - Player: Id, Name, GameRoomId, Score, IsCreator, JoinOrder, ConnectionId
  - Category: Id, Name, Description, QuestionCards[]
  - QuestionCard: Id, CategoryId, Question, Answers[], CorrectAnswerIndex, IsUsed
  - Answer: Id, Text, IsCorrect
  - GameState: CurrentPlayerId, TurnStartTime, QuestionInProgress, PlayersAnswered[]
  ```

**Task 1.3: Enums and Constants**
- **Function:** DefineGameEnums()
- **Details:**
  ```csharp
  - GameStatus: Waiting, InProgress, Ended
  - GameMode: TurnMode, SpeedMode
  - PlayerStatus: Waiting, Active, Answered, Disconnected
  - TurnPhase: SelectingQuestion, AnsweringQuestion, ShowingResults
  ```

**Acceptance Criteria:**
- Project builds successfully
- All domain models are defined with proper relationships
- Enums cover all game states mentioned in documentation

### Sprint 2: Static Data Layer & In-Memory Storage (Day 2-3)

**Epic:** Data Management Foundation

**User Stories:**
- As the system, I need access to static trivia questions so the game can function
- As the system, I need in-memory storage to manage game sessions

**Tasks:**

**Task 2.1: Static Data Implementation**
- **Function:** CreateStaticQuestionsDatabase()
- **Details:**
  - Create 6 categories (70s Rock, Metallica, Guess the Guitar, Album Covers, Guess the Concert, 80s Metal)
  - Each category contains 15-20 question cards
  - Each question has 4 multiple choice answers
  - Implement data as static readonly collections

**Task 2.2: In-Memory Storage Service**
- **Function:** ImplementInMemoryStorage()
- **Details:**
  ```csharp
  public class InMemoryStorage
  {
      private static Dictionary<string, GameRoom> _gameRooms = new();
      private static Dictionary<string, Player> _players = new();
      
      // Methods to implement:
      - AddGameRoom(GameRoom room)
      - GetGameRoom(string code)
      - UpdateGameRoom(GameRoom room)
      - RemoveGameRoom(string code)
      - AddPlayer(Player player)
      - GetPlayer(string playerId)
      - GetPlayersByGameRoom(string gameCode)
      - RemovePlayer(string playerId)
  }
  ```

**Task 2.3: Question Service**
- **Function:** CreateQuestionService()
- **Details:**
  ```csharp
  public interface IQuestionService
  {
      List<Category> GetAllCategories();
      Category GetCategoryById(int categoryId);
      QuestionCard GetRandomQuestionFromCategory(int categoryId, List<int> usedQuestionIds);
      QuestionCard GetQuestionById(int questionId);
      bool MarkQuestionAsUsed(int questionId, string gameCode);
  }
  ```

**Acceptance Criteria:**
- Static data contains at least 90 total questions across 6 categories
- In-memory storage can handle concurrent access
- Question service can retrieve and manage questions

### Sprint 3: Game Service Layer (Day 3-4)

**Epic:** Core Game Logic Implementation

**User Stories:**
- As a player, I need to create and join games so I can play with friends
- As the system, I need to manage game state transitions

**Tasks:**

**Task 3.1: Game Management Service**
- **Function:** ImplementGameService()
- **Details:**
  ```csharp
  public interface IGameService
  {
      Task<GameRoom> CreateGameAsync(string creatorName);
      Task<GameRoom> JoinGameAsync(string gameCode, string playerName);
      Task<bool> SelectCategoriesAsync(string gameCode, int[] categoryIds);
      Task<bool> StartGameAsync(string gameCode);
      Task<GameRoom> GetGameStatusAsync(string gameCode);
      Task<bool> LeaveGameAsync(string gameCode, string playerId);
      string GenerateUniqueGameCode();
  }
  ```

**Task 3.2: Player Management Service**
- **Function:** ImplementPlayerService()
- **Details:**
  ```csharp
  public interface IPlayerService
  {
      Task<Player> CreatePlayerAsync(string name, string gameCode, bool isCreator);
      Task<Player> GetPlayerAsync(string playerId);
      Task<List<Player>> GetGamePlayersAsync(string gameCode);
      Task<bool> UpdatePlayerScoreAsync(string playerId, int points);
      Task<bool> SetPlayerConnectionAsync(string playerId, string connectionId);
  }
  ```

**Task 3.3: Turn Management Logic**
- **Function:** ImplementTurnManagement()
- **Details:**
  ```csharp
  public class TurnManager
  {
      public Player GetCurrentPlayer(GameRoom room);
      public Player GetNextPlayer(GameRoom room);
      public bool AdvanceTurn(GameRoom room);
      public bool IsPlayerTurn(GameRoom room, string playerId);
      public TimeSpan GetRemainingTime(GameRoom room, TurnPhase phase);
  }
  ```

**Acceptance Criteria:**
- Game rooms can be created with unique codes
- Players can join games (2-4 players)
- Game creator can select 3-6 categories
- Turn order is maintained correctly

### Sprint 4: SignalR Hub Implementation (Day 4-5)

**Epic:** Real-time Communication Layer

**User Stories:**
- As a player, I need real-time updates so I know when it's my turn
- As a player, I need to see other players' actions immediately

**Tasks:**

**Task 4.1: Core SignalR Hub**
- **Function:** ImplementGameHub()
- **Details:**
  ```csharp
  public class GameHub : Hub
  {
      // Connection Management
      public async Task JoinGameGroup(string gameCode, string playerId)
      public async Task LeaveGameGroup(string gameCode)
      public override async Task OnDisconnectedAsync(Exception exception)
      
      // Game Flow Methods
      public async Task CreateGame(string creatorName)
      public async Task JoinGame(string gameCode, string playerName)
      public async Task SelectCategories(string gameCode, int[] categoryIds)
      public async Task StartGame(string gameCode)
      public async Task SelectQuestion(string gameCode, int questionId)
      public async Task SubmitAnswer(string gameCode, int answerIndex)
      public async Task LeaveGame(string gameCode)
  }
  ```

**Task 4.2: SignalR Event Definitions**
- **Function:** DefineSignalREvents()
- **Details:**
  ```csharp
  // Client Events (Hub -> Client)
  - PlayerJoined(PlayerDto player)
  - PlayerLeft(string playerId)
  - CategoriesSelected(CategoryDto[] categories)
  - GameStarted(GameRoomDto gameRoom)
  - TurnStarted(string currentPlayerId, int timeLimit)
  - QuestionSelected(QuestionDto question, string currentPlayerId)
  - PlayerAnswered(string playerId, bool isCorrect)
  - QuestionEnded(QuestionResultDto result)
  - GameEnded(LeaderboardDto leaderboard)
  - PlayerDisconnected(string playerId)
  ```

**Task 4.3: Connection Management**
- **Function:** ImplementConnectionTracking()
- **Details:**
  - Track player connection IDs
  - Handle reconnection scenarios
  - Manage group memberships for game rooms
  - Implement heartbeat/ping for connection monitoring

**Acceptance Criteria:**
- All players receive real-time updates
- Connection drops are handled gracefully
- Players can reconnect to ongoing games

### Sprint 5: Turn Flow Implementation (Day 5-6)

**Epic:** Core Game Turn Mechanics

**User Stories:**
- As a player, I need to select questions on my turn
- As a player, I need to answer questions within the time limit
- As a player, I need to see results after each question

**Tasks:**

**Task 5.1: Question Selection Phase**
- **Function:** ImplementQuestionSelection()
- **Details:**
  ```csharp
  public async Task HandleQuestionSelection(string gameCode, string playerId, int questionId)
  {
      // Validate it's player's turn
      // Check question is available
      // Start 60-second timer
      // Broadcast question to all players
      // Set game state to answering phase
  }
  ```

**Task 5.2: Answer Submission Logic**
- **Function:** ImplementAnswerHandling()
- **Details:**
  ```csharp
  public async Task HandleAnswerSubmission(string gameCode, string playerId, int answerIndex)
  {
      // Validate it's correct player answering
      // Check if answer is correct
      // If correct: end question, show results
      // If wrong: move to next player silently
      // Handle timeout scenarios
      // Track all player attempts
  }
  ```

**Task 5.3: Results Display System**
- **Function:** ImplementResultsDisplay()
- **Details:**
  ```csharp
  public async Task ShowQuestionResults(string gameCode, QuestionCard question, Dictionary<string, int> playerAnswers)
  {
      // Create results DTO with:
      // - Correct answer highlighted
      // - All player attempts
      // - Score updates
      // - Player profile pictures/names
      // Display for 5-10 seconds
      // Advance to next turn
  }
  ```

**Task 5.4: Timer Management**
- **Function:** ImplementTimerSystem()
- **Details:**
  - 60-second timer for question selection
  - 15-30 second timer for answering
  - Auto-advance on timeout
  - Timer synchronization across all clients

**Acceptance Criteria:**
- Players can only act during their turn
- Timers work correctly and sync across clients
- Wrong answers don't reveal information to other players
- Results show all attempts after question ends

### Sprint 6: Game State Management (Day 6-7)

**Epic:** Advanced Game Logic and State Transitions

**User Stories:**
- As the system, I need to maintain consistent game state across all clients
- As a player, I need the game to handle edge cases gracefully

**Tasks:**

**Task 6.1: Game State Validation**
- **Function:** ImplementStateValidation()
- **Details:**
  ```csharp
  public class GameStateValidator
  {
      public bool ValidatePlayerAction(GameRoom room, string playerId, string action);
      public bool ValidateGameTransition(GameStatus from, GameStatus to);
      public bool ValidateTurnAction(GameRoom room, string playerId, TurnPhase currentPhase);
      public List<string> GetValidActionsForPlayer(GameRoom room, string playerId);
  }
  ```

**Task 6.2: Score Calculation System**
- **Function:** ImplementScoringSystem()
- **Details:**
  ```csharp
  public class ScoreCalculator
  {
      public int CalculateQuestionScore(bool isCorrect, TimeSpan responseTime);
      public PlayerScore[] CalculateFinalScores(GameRoom room);
      public void UpdatePlayerScore(Player player, int points);
      public LeaderboardEntry[] GenerateLeaderboard(List<Player> players);
  }
  ```

**Task 6.3: Error Handling and Recovery**
- **Function:** ImplementErrorHandling()
- **Details:**
  - Handle player disconnections during their turn
  - Recover from invalid state transitions
  - Manage concurrent action attempts
  - Implement automatic game cleanup

**Task 6.4: Game End Logic**
- **Function:** ImplementGameEndLogic()
- **Details:**
  ```csharp
  public async Task HandleGameEnd(GameRoom room)
  {
      // Calculate final scores
      // Generate leaderboard
      // Broadcast results to all players
      // Clean up game room after delay
      // Update player statistics (if needed)
  }
  ```

**Acceptance Criteria:**
- Game state remains consistent across all clients
- Edge cases are handled without crashing
- Scoring system works correctly
- Games end properly when all questions are used

### Sprint 7: REST API Controllers (Day 7-8)

**Epic:** HTTP API Endpoints for Game Management

**User Stories:**
- As a client application, I need REST endpoints to query game state
- As a developer, I need fallback mechanisms when SignalR fails

**Tasks:**

**Task 7.1: Game Controller Implementation**
- **Function:** ImplementGameController()
- **Details:**
  ```csharp
  [ApiController]
  [Route("api/[controller]")]
  public class GameController : ControllerBase
  {
      [HttpPost("create")]
      public async Task<ActionResult<GameRoomDto>> CreateGame(CreateGameRequest request)
      
      [HttpPost("{gameCode}/join")]
      public async Task<ActionResult<PlayerDto>> JoinGame(string gameCode, JoinGameRequest request)
      
      [HttpGet("{gameCode}")]
      public async Task<ActionResult<GameRoomDto>> GetGameStatus(string gameCode)
      
      [HttpPost("{gameCode}/categories")]
      public async Task<ActionResult> SelectCategories(string gameCode, SelectCategoriesRequest request)
      
      [HttpPost("{gameCode}/start")]
      public async Task<ActionResult> StartGame(string gameCode)
      
      [HttpDelete("{gameCode}/players/{playerId}")]
      public async Task<ActionResult> LeaveGame(string gameCode, string playerId)
  }
  ```

**Task 7.2: Category Controller**
- **Function:** ImplementCategoryController()
- **Details:**
  ```csharp
  [ApiController]
  [Route("api/[controller]")]
  public class CategoryController : ControllerBase
  {
      [HttpGet]
      public async Task<ActionResult<List<CategoryDto>>> GetAllCategories()
      
      [HttpGet("{categoryId}")]
      public async Task<ActionResult<CategoryDto>> GetCategory(int categoryId)
      
      [HttpGet("{categoryId}/questions")]
      public async Task<ActionResult<List<QuestionDto>>> GetCategoryQuestions(int categoryId)
  }
  ```

**Task 7.3: DTO Implementation**
- **Function:** CreateDataTransferObjects()
- **Details:**
  ```csharp
  // DTOs to implement:
  - GameRoomDto: Sanitized game room data for clients
  - PlayerDto: Player information without sensitive data
  - CategoryDto: Category with question count
  - QuestionDto: Question with answers but no correct answer indicator
  - QuestionResultDto: Complete question results
  - LeaderboardDto: Final game results
  - CreateGameRequest, JoinGameRequest, etc.
  ```

**Task 7.4: API Documentation**
- **Function:** SetupSwaggerDocumentation()
- **Details:**
  - Configure Swagger/OpenAPI
  - Add comprehensive API documentation
  - Include request/response examples
  - Document SignalR events

**Acceptance Criteria:**
- All REST endpoints work correctly
- API documentation is complete and accurate
- DTOs properly sanitize sensitive information
- Error responses are consistent and helpful

### Sprint 8: Testing & Demo Preparation (Day 8-9)

**Epic:** Quality Assurance and Demo Setup

**User Stories:**
- As a stakeholder, I need a working demo to evaluate SignalR capabilities
- As a developer, I need confidence that the core functionality works

**Tasks:**

**Task 8.1: Integration Testing**
- **Function:** CreateIntegrationTests()
- **Details:**
  ```csharp
  // Test scenarios:
  - Complete game flow with 2 players
  - Complete game flow with 4 players
  - Player disconnection and reconnection
  - Timeout scenarios
  - Concurrent action attempts
  - Invalid state transitions
  - Game room cleanup
  ```

**Task 8.2: Load Testing**
- **Function:** PerformLoadTesting()
- **Details:**
  - Test multiple concurrent games
  - Measure SignalR connection limits
  - Test message throughput
  - Monitor memory usage
  - Identify bottlenecks

**Task 8.3: Demo Client Application**
- **Function:** CreateDemoClient()
- **Details:**
  - Simple HTML/JavaScript client or React app
  - All core game functionality
  - Clean, functional UI
  - Real-time updates working
  - Multiple browser support

**Task 8.4: Performance Monitoring**
- **Function:** ImplementMonitoring()
- **Details:**
  - Add logging for key game events
  - Monitor SignalR connection health
  - Track game completion rates
  - Measure response times

**Acceptance Criteria:**
- Complete game can be played by 4 players
- SignalR performance meets requirements
- Demo is ready for stakeholder review
- All core features work as documented

## Technical Considerations for SignalR Evaluation

### SignalR Capabilities Assessment:

**Strengths for Rock Rivals:**
- Real-time bidirectional communication perfect for turn-based games
- Built-in connection management and reconnection
- Group management ideal for game rooms
- Scales well for small group multiplayer (2-4 players)
- Strong integration with .NET Core ecosystem

**Potential Limitations to Test:**
- Connection limits per server instance
- Message delivery guarantees
- Handling of rapid sequential messages
- Browser compatibility across devices

### Key Metrics to Measure:
- Maximum concurrent connections
- Message latency (should be <100ms for good UX)
- Connection stability over time
- Memory usage per game room
- CPU usage during peak activity

### Success Criteria:
- All 4 players can join and play simultaneously
- Turn transitions happen within 1 second
- No message loss during normal gameplay
- Graceful handling of player disconnections
- Smooth experience across different browsers/devices

This sprint plan will give you a comprehensive proof of concept to evaluate SignalR's suitability for Rock Rivals before committing to full database integration and production development.