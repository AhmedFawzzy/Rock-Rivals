using Rock_Rivals_BackEnd.Data;
using Rock_Rivals_BackEnd.Enums;
using Rock_Rivals_BackEnd.Models.Game;
using Rock_Rivals_BackEnd.Services.Interfaces;
using System.Data;

namespace Rock_Rivals_BackEnd.Services;

/// <summary>
/// Service for re-hydrating game sessions from database when they don't exist in memory
/// </summary>
public class GameRehydrationService : IGameRehydrationService
{
    private readonly IRockRivalsService _rockRivalsService;
    private readonly InMemoryStorage _storage;
    private readonly IQuestionService _questionService;
    private readonly IGameStateMappingService _gameStateMapping;
    private readonly ILogger<GameRehydrationService> _logger;
    private readonly IApplicationLogger? _appLogger;

    public GameRehydrationService(
        IRockRivalsService rockRivalsService,
        InMemoryStorage storage,
        IQuestionService questionService,
        IGameStateMappingService gameStateMapping,
        ILogger<GameRehydrationService> logger,
        IApplicationLogger? appLogger = null)
    {
        _rockRivalsService = rockRivalsService;
        _storage = storage;
        _questionService = questionService;
        _gameStateMapping = gameStateMapping;
        _logger = logger;
        _appLogger = appLogger;
    }

    public async Task<bool> IsGameInMemoryAsync(string gameCode)
    {
        return await Task.FromResult(_storage.GetGameRoom(gameCode) != null);
    }

    public async Task<GameRoom?> EnsureGameInMemoryAsync(string gameCode)
    {
        // Check if game already exists in memory
        var existingGame = _storage.GetGameRoom(gameCode);
        if (existingGame != null)
        {
            _logger.LogInformation($"Game {gameCode} already exists in memory");
            return existingGame;
        }

        // Re-hydrate from database
        _logger.LogInformation($"Game {gameCode} not found in memory, attempting re-hydration from database");
        return await RehydrateGameAsync(gameCode);
    }

    public async Task<GameRoom?> RehydrateGameAsync(string gameCode)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("GameRehydrationService", nameof(GameRehydrationService), nameof(RehydrateGameAsync), 
                new Dictionary<string, object?> { ["gameCode"] = gameCode }, correlationId);
        }

        try
        {
            // Fetch game data from database by code
            var gameTable = await _rockRivalsService.GetActiveGameByCodeAsync(gameCode);
            
            if (gameTable.Rows.Count == 0)
            {
                _logger.LogWarning($"Game {gameCode} not found in database");
                _appLogger?.LogBranchDecision("GameRehydrationService", "GameFoundInDB", "NotFound", 
                    new { gameCode }, correlationId);
                return null;
            }

            var gameRow = gameTable.Rows[0];
            var gameId = Convert.ToInt32(gameRow["id"]);

            _logger.LogInformation($"Found game {gameCode} (ID: {gameId}) in database, beginning re-hydration");

            // Re-hydrate using game ID
            return await RehydrateGameAsync(gameId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error re-hydrating game {gameCode}");
            _appLogger?.LogError("GameRehydrationService", $"Exception in {nameof(RehydrateGameAsync)}", ex, 
                new Dictionary<string, object?> { ["gameCode"] = gameCode }, correlationId);
            return null;
        }
    }

    public async Task<GameRoom?> RehydrateGameAsync(int gameId)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("GameRehydrationService", nameof(GameRehydrationService), nameof(RehydrateGameAsync), 
                new Dictionary<string, object?> { ["gameId"] = gameId }, correlationId);
        }

        try
        {
            _logger.LogInformation($"Re-hydrating game with ID {gameId}");

            // Fetch all required data from database
            var gameTable = await _rockRivalsService.GetActiveGameByIdAsync(gameId);
            var playersTable = await _rockRivalsService.GetPlayersByGameIdAsync(gameId);
            var categoriesTable = await _rockRivalsService.GetCategoriesByGameIdAsync(gameId);
            var questionsTable = await _rockRivalsService.GetActiveGameQuestionsByGameIdAsync(gameId);

            if (gameTable.Rows.Count == 0)
            {
                _logger.LogWarning($"Game ID {gameId} not found in database");
                return null;
            }

            var gameRow = gameTable.Rows[0];

            // Reconstruct GameRoom object
            var gameRoom = await MapDatabaseToGameRoom(gameRow, playersTable, categoriesTable, questionsTable);

            if (gameRoom == null)
            {
                _logger.LogError($"Failed to map database data to GameRoom for game ID {gameId}");
                return null;
            }

            // Add to in-memory storage
            _storage.AddGameRoom(gameRoom);
            _logger.LogInformation($"Successfully re-hydrated game {gameRoom.Code} (ID: {gameId}) with {gameRoom.Players.Count} players");

            _appLogger?.LogStateChange("GameRehydrationService", "GameRehydrated", null, 
                new { gameCode = gameRoom.Code, gameId, playerCount = gameRoom.Players.Count }, correlationId);

            return gameRoom;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error re-hydrating game ID {gameId}");
            _appLogger?.LogError("GameRehydrationService", $"Exception in {nameof(RehydrateGameAsync)}", ex, 
                new Dictionary<string, object?> { ["gameId"] = gameId }, correlationId);
            return null;
        }
    }

    private async Task<GameRoom?> MapDatabaseToGameRoom(DataRow gameRow, DataTable playersTable, 
        DataTable categoriesTable, DataTable questionsTable)
    {
        try
        {
            // Map basic game properties
            var gameRoom = new GameRoom
            {
                Code = gameRow["code"]?.ToString() ?? string.Empty,
                Name = gameRow["title"]?.ToString() ?? string.Empty,
                CreatedAt = gameRow["entry_date_utc"] != DBNull.Value 
                    ? Convert.ToDateTime(gameRow["entry_date_utc"]) 
                    : DateTime.UtcNow,
                MaxPlayers = 4, // Default, could be stored in DB if needed
                IsPublic = true, // Default, could be stored in DB if needed
                IsStaticRoom = true, // Make rehydrated games static by default
                LastActivity = DateTime.UtcNow,
                CurrentTurn = 0 // Will be calculated from game state
            };

            // Map game status
            var currentState = Convert.ToInt32(gameRow["current_state"]);
            var isActive = Convert.ToInt32(gameRow["is_active"]);
            var isCompleted = Convert.ToInt32(gameRow["is_completed"]);

            if (isCompleted == 1)
            {
                gameRoom.Status = GameStatus.Ended;
            }
            else if (isActive == 1 && gameRow["started_at"] != DBNull.Value)
            {
                gameRoom.Status = GameStatus.InProgress;
            }
            else
            {
                gameRoom.Status = GameStatus.Waiting;
            }

            _logger.LogInformation($"Game {gameRoom.Code} status: {gameRoom.Status}, currentState: {currentState}, isActive: {isActive}, isCompleted: {isCompleted}");

            // Map players
            var players = new List<Player>();
            var creatorPlayerId = Convert.ToInt32(gameRow["creator_player_id"]);

            foreach (DataRow playerRow in playersTable.Rows)
            {
                var playerRecordId = Convert.ToInt32(playerRow["id"]);
                var player = new Player
                {
                    Id = playerRow["player_id"]?.ToString() ?? string.Empty,
                    Name = playerRow["player_name"]?.ToString() ?? "Unknown",
                    GameRoomId = gameRoom.Code,
                    Score = playerRow["points"] != DBNull.Value ? Convert.ToInt32(playerRow["points"]) : 0,
                    IsCreator = playerRecordId == creatorPlayerId,
                    JoinOrder = playerRow["join_order"] != DBNull.Value ? Convert.ToInt32(playerRow["join_order"]) - 1 : 0, // DB is 1-indexed
                    ConnectionId = string.Empty, // Will be set on reconnection
                    LastActivity = DateTime.UtcNow
                };

                // Map player status - default to disconnected, will be updated on reconnection
                var playerStatus = playerRow["player_status"] != DBNull.Value ? Convert.ToInt32(playerRow["player_status"]) : 1;
                player.Status = PlayerStatus.Disconnected; // Force disconnected state, players must reconnect

                // Store userId if available
                player.UserId = playerRow["player_id"]?.ToString();

                players.Add(player);
                
                // Add player to storage
                _storage.AddPlayer(player);

                if (player.IsCreator)
                {
                    gameRoom.CreatorId = player.Id;
                }

                _logger.LogInformation($"Re-hydrated player: {player.Name} (ID: {player.Id}, Score: {player.Score}, JoinOrder: {player.JoinOrder}, IsCreator: {player.IsCreator})");
            }

            gameRoom.Players = players.OrderBy(p => p.JoinOrder).ToList();

            // Map selected categories
            var selectedCategories = new List<int>();
            foreach (DataRow categoryRow in categoriesTable.Rows)
            {
                var categoryId = Convert.ToInt32(categoryRow["category_id"]);
                selectedCategories.Add(categoryId);
            }
            gameRoom.SelectedCategories = selectedCategories;

            _logger.LogInformation($"Re-hydrated {selectedCategories.Count} categories for game {gameRoom.Code}");

            // Map used questions
            var usedQuestions = new List<int>();
            foreach (DataRow questionRow in questionsTable.Rows)
            {
                var isSelected = questionRow["is_selected"] != DBNull.Value ? Convert.ToInt32(questionRow["is_selected"]) : 0;
                if (isSelected == 1)
                {
                    var questionId = Convert.ToInt32(questionRow["question_id"]);
                    usedQuestions.Add(questionId);
                }
            }
            gameRoom.UsedQuestionIds = usedQuestions;

            _logger.LogInformation($"Re-hydrated {usedQuestions.Count} used questions for game {gameRoom.Code}");

            // Map game state
            await MapGameState(gameRoom, currentState, playersTable);

            return gameRoom;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error mapping database data to GameRoom");
            return null;
        }
    }

    private async Task MapGameState(GameRoom gameRoom, int currentStateId, DataTable playersTable)
    {
        try
        {
            // Set current game state ID
            gameRoom.GameState.CurrentGameStateId = currentStateId;

            // Map state ID to TurnPhase for backward compatibility
            var stateTitle = _gameStateMapping.GetStateTitleById(currentStateId);
            if (stateTitle != null)
            {
                if (stateTitle.Contains("Question Selection", StringComparison.OrdinalIgnoreCase) || 
                    stateTitle.Contains("Waiting for Question", StringComparison.OrdinalIgnoreCase))
                {
#pragma warning disable CS0618 // Type or member is obsolete
                    gameRoom.GameState.CurrentPhase = TurnPhase.SelectingQuestion;
#pragma warning restore CS0618
                }
                else if (stateTitle.Contains("Waiting for Answer", StringComparison.OrdinalIgnoreCase) || 
                         stateTitle.Contains("Answer", StringComparison.OrdinalIgnoreCase))
                {
#pragma warning disable CS0618 // Type or member is obsolete
                    gameRoom.GameState.CurrentPhase = TurnPhase.AnsweringQuestion;
#pragma warning restore CS0618
                }
                else if (stateTitle.Contains("Showing Message", StringComparison.OrdinalIgnoreCase) || 
                         stateTitle.Contains("Result", StringComparison.OrdinalIgnoreCase))
                {
#pragma warning disable CS0618 // Type or member is obsolete
                    gameRoom.GameState.CurrentPhase = TurnPhase.ShowingResults;
#pragma warning restore CS0618
                }
                else
                {
#pragma warning disable CS0618 // Type or member is obsolete
                    gameRoom.GameState.CurrentPhase = TurnPhase.SelectingQuestion; // Default
#pragma warning restore CS0618
                }
            }

            // Find current turn player from database
            var currentTurnPlayer = playersTable.AsEnumerable()
                .FirstOrDefault(row => row["is_current_turn"] != DBNull.Value && Convert.ToInt32(row["is_current_turn"]) == 1);

            if (currentTurnPlayer != null)
            {
                var currentPlayerId = currentTurnPlayer["player_id"]?.ToString();
                gameRoom.GameState.CurrentPlayerId = currentPlayerId ?? string.Empty;
                gameRoom.GameState.TurnOwnerId = currentPlayerId; // Same as current player for re-hydrated games
                
                _logger.LogInformation($"Set current player to: {currentPlayerId} for game {gameRoom.Code}");
            }
            else if (gameRoom.Players.Count > 0)
            {
                // Fallback: set to creator or first player
                var firstPlayer = gameRoom.Players.OrderBy(p => p.JoinOrder).First();
                gameRoom.GameState.CurrentPlayerId = firstPlayer.Id;
                gameRoom.GameState.TurnOwnerId = firstPlayer.Id;
                
                _logger.LogWarning($"No current turn player found in DB, defaulting to first player: {firstPlayer.Id}");
            }

            // Reset timer-related state (timers will restart on reconnection)
            gameRoom.GameState.TurnStartTime = DateTime.UtcNow;
            gameRoom.GameState.QuestionStartTime = DateTime.UtcNow;
            gameRoom.GameState.QuestionInProgress = false;
            gameRoom.GameState.CurrentQuestionId = null; // Clear current question, will be set if game resumes mid-question
            gameRoom.GameState.PlayersAnswered = new List<string>();
            gameRoom.GameState.PlayerAnswers = new Dictionary<string, int>();

            _logger.LogInformation($"Mapped game state for {gameRoom.Code}: StateId={currentStateId}, Phase={gameRoom.GameState.CurrentPhase}, CurrentPlayer={gameRoom.GameState.CurrentPlayerId}");

            await Task.CompletedTask;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error mapping game state for game {gameRoom.Code}");
            throw;
        }
    }
}
