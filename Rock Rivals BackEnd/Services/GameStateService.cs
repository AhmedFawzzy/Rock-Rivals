using Rock_Rivals_BackEnd.Data;
using Rock_Rivals_BackEnd.Enums;
using Rock_Rivals_BackEnd.Services.Interfaces;
using Microsoft.AspNetCore.SignalR;
using Rock_Rivals_BackEnd.Hubs;
using System.Diagnostics;

namespace Rock_Rivals_BackEnd.Services;

public class GameStateService : IGameStateService
{
    private readonly InMemoryStorage _storage;
    private readonly IGameService _gameService;
    private readonly IPlayerService _playerService;
    private readonly IQuestionService _questionService;
    private readonly IHubContext<GameHub> _hubContext;
    private readonly ILogger<GameStateService> _logger;
    private readonly ICacheToDatabaseSyncService? _syncService;
    private readonly IGameStateMappingService _gameStateMapping;
    private readonly ITimerMappingService _timerMapping;
    private readonly IRockRivalsService _rockRivalsService;
    private readonly IMinimalLogger _minimalLogger;

    // Timer durations from database
    private int QuestionSelectionDuration => _timerMapping.GetQuestionSelectionDuration();
    private int AnswerPhaseDuration => _timerMapping.GetAnswerPhaseDuration();
    private int ReadingTimeDuration => _timerMapping.GetReadingTimeDuration();
    private int UIFeedbackDelay => _timerMapping.GetUIFeedbackDelay();
    private int QuestionEndDelay => _timerMapping.GetQuestionEndDelay();

    public GameStateService(InMemoryStorage storage, IGameService gameService, 
                           IPlayerService playerService, IQuestionService questionService,
                           IHubContext<GameHub> hubContext, 
                           ILogger<GameStateService> logger, IGameStateMappingService gameStateMapping,
                           ITimerMappingService timerMapping, IRockRivalsService rockRivalsService,
                           IMinimalLogger minimalLogger,
                           ICacheToDatabaseSyncService? syncService = null, IApplicationLogger? appLogger = null)
    {
        _storage = storage;
        _gameService = gameService;
        _playerService = playerService;
        _questionService = questionService;
        _hubContext = hubContext;
        _logger = logger;
        _gameStateMapping = gameStateMapping;
        _timerMapping = timerMapping;
        _rockRivalsService = rockRivalsService;
        _syncService = syncService;
        _minimalLogger = minimalLogger;

        // Initialize game state mapping and timer mapping on startup
        _ = Task.Run(async () => 
        {
            await _gameStateMapping.InitializeAsync();
            await _timerMapping.InitializeAsync();
        });
    }

    /// <summary>
    /// Helper method to get current phase and player ID for event payloads
    /// </summary>
    private (string Phase, string? Index) GetEventStateInfo(string gameCode)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null)
        {
            return (Phase: "", Index: null);
        }

        var phase = gameRoom.GameState.CurrentGameStateId.HasValue
            ? _gameStateMapping.GetStateTitleById(gameRoom.GameState.CurrentGameStateId.Value) ?? ""
            : "";

        var index = gameRoom.GameState.CurrentPlayerId;

        return (Phase: phase, Index: index);
    }

    public async Task<bool> TransitionToPhase(string gameCode, TurnPhase newPhase)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var gameRoom = _storage.GetGameRoom(gameCode);
            if (gameRoom == null || !CanTransitionTo(gameRoom, newPhase))
            {
                _minimalLogger.LogError("GameStateService", "TransitionToPhase", null, 
                    new { gameCode, newPhase = newPhase.ToString() }, 
                    "Cannot transition to phase");
                stopwatch.Stop();
                return false;
            }

            var oldPhase = gameRoom.GameState.CurrentPhase ?? TurnPhase.SelectingQuestion; // Default to SelectingQuestion if null
            gameRoom.GameState.CurrentPhase = newPhase;
            _storage.UpdateGameRoom(gameRoom);

            _logger.LogInformation($"Game {gameCode} transitioned from {oldPhase} to {newPhase}");

            // Handle phase-specific logic
            await HandlePhaseTransition(gameCode, oldPhase, newPhase);

            _minimalLogger.LogInfo("GameStateService", "TransitionToPhase", null, 
                input: new { gameCode, oldPhase = oldPhase.ToString() }, 
                output: new { newPhase = newPhase.ToString() }, 
                action: "Phase transition", 
                executionTimeMs: stopwatch.Elapsed.TotalMilliseconds);

            stopwatch.Stop();
            return true;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _minimalLogger.LogError("GameStateService", "TransitionToPhase", null, 
                new { gameCode, newPhase = newPhase.ToString() }, 
                ex.Message);
            throw;
        }
    }

    public async Task<bool> StartFirstTurn(string gameCode)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var gameRoom = _storage.GetGameRoom(gameCode);
            if (gameRoom == null || gameRoom.Status != GameStatus.InProgress)
            {
                _minimalLogger.LogError("GameStateService", "StartFirstTurn", null, 
                    new { gameCode }, 
                    "Game room not found or not in progress");
                stopwatch.Stop();
                return false;
            }

            // Notify clients to cancel all timers
            await _hubContext.Clients.Group(gameCode).SendAsync("AllTimersCancelled");

            // Get the current player (should be the creator)
            var currentPlayer = await _gameService.GetCurrentPlayerAsync(gameCode);
            if (currentPlayer == null)
            {
                _minimalLogger.LogError("GameStateService", "StartFirstTurn", null, 
                    new { gameCode }, 
                    "Current player not found");
                stopwatch.Stop();
                return false;
            }

            var selectingQuestionStateId = _gameStateMapping.GetSelectingQuestionStateId();

            // ✅ Set BOTH turn owner and current player
            gameRoom.GameState.TurnOwnerId = currentPlayer.Id;
            gameRoom.GameState.CurrentPlayerId = currentPlayer.Id;
            gameRoom.GameState.CurrentGameStateId = selectingQuestionStateId;
            gameRoom.GameState.CurrentPhase = TurnPhase.SelectingQuestion; // Backward compatibility
            gameRoom.GameState.CurrentQuestionId = null;
            gameRoom.GameState.PlayersAnswered.Clear();
            gameRoom.GameState.PlayerAnswers.Clear();
            gameRoom.GameState.TurnStartTime = DateTime.UtcNow;

            _storage.UpdateGameRoom(gameRoom);

            // Update database state
            _ = Task.Run(async () => await UpdateGameStateInDatabaseAsync(gameCode, selectingQuestionStateId));

            var currentStateName = _gameStateMapping.GetStateTitleById(selectingQuestionStateId);

            // ✅ TurnStarted WITHOUT PlayerContinues
            await _hubContext.Clients.Group(gameCode).SendAsync("TurnStarted", new
            {
                CurrentPlayerId = currentPlayer.Id,
                CurrentPlayerName = currentPlayer.Name,
                TimeLimit = QuestionSelectionDuration,
                Duration = QuestionSelectionDuration,
                Phase = currentStateName ?? "",
                Index = currentPlayer.Id
            });

            _logger.LogInformation($"Started first turn for {currentPlayer.Name} (TurnOwner={currentPlayer.Id}) in game {gameCode}");
            
            _minimalLogger.LogInfo("GameStateService", "StartFirstTurn", currentPlayer.Id, 
                input: new { gameCode }, 
                output: new { playerId = currentPlayer.Id, playerName = currentPlayer.Name }, 
                action: "First turn started", 
                executionTimeMs: stopwatch.Elapsed.TotalMilliseconds);

            stopwatch.Stop();
            return true;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _minimalLogger.LogError("GameStateService", "StartFirstTurn", null, 
                new { gameCode }, 
                ex.Message);
            throw;
        }
    }


    public async Task<bool> StartNewTurn(string gameCode)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var gameRoom = _storage.GetGameRoom(gameCode);
            if (gameRoom == null || gameRoom.Status != GameStatus.InProgress)
            {
                _minimalLogger.LogError("GameStateService", "StartNewTurn", null, 
                    new { gameCode }, 
                    "Game room not found or not in progress");
                stopwatch.Stop();
                return false;
            }

            // Check if game should end (all questions used up)
            var gameEnded = await CheckAndHandleGameEnd(gameCode);
            if (gameEnded)
            {
                _minimalLogger.LogSimple("GameStateService", "StartNewTurn", null, 
                    $"Game {gameCode} ended (all questions used)", stopwatch.Elapsed.TotalMilliseconds);
                stopwatch.Stop();
                return false;
            }

            // Check if all players are disconnected
            var allDisconnected = await CheckAndHandleAllPlayersDisconnected(gameCode);
            if (allDisconnected)
            {
                _minimalLogger.LogSimple("GameStateService", "StartNewTurn", null, 
                    $"Game {gameCode} ended (all players disconnected)", stopwatch.Elapsed.TotalMilliseconds);
                stopwatch.Stop();
                return false;
            }

            var activePlayers = gameRoom.Players
                .Where(p => p.Status != PlayerStatus.Disconnected)
                .ToList();

            if (activePlayers.Count == 0)
            {
                _logger.LogWarning($"StartNewTurn: No active players in game {gameCode}, ending game");
                await HandleGameEndDueToDisconnections(gameCode);
                stopwatch.Stop();
                return false;
            }

            // Notify clients to cancel all timers
            await _hubContext.Clients.Group(gameCode).SendAsync("AllTimersCancelled");

            // ✅ Advance turn based on TurnOwnerId (fixed rotation)
            await _gameService.AdvanceTurnAsync(gameCode);
            var updatedGameRoom = _storage.GetGameRoom(gameCode);

            if (updatedGameRoom == null)
            {
                _logger.LogError($"StartNewTurn: Updated GameRoom not found for game {gameCode} after advancing turn");
                stopwatch.Stop();
                return false;
            }

            // ✅ Get the new turn owner
            var newTurnOwner = updatedGameRoom.Players
                .FirstOrDefault(p => p.Id == updatedGameRoom.GameState.TurnOwnerId);

            if (newTurnOwner == null || newTurnOwner.Status == PlayerStatus.Disconnected)
            {
                _logger.LogError($"StartNewTurn: New turn owner is invalid in game {gameCode}");
                await HandleGameEndDueToDisconnections(gameCode);
                stopwatch.Stop();
                return false;
            }

            var selectingQuestionStateId = _gameStateMapping.GetSelectingQuestionStateId();
            updatedGameRoom.GameState.CurrentGameStateId = selectingQuestionStateId;
            updatedGameRoom.GameState.CurrentPhase = TurnPhase.SelectingQuestion;

            // ✅ Set CurrentPlayerId to match TurnOwnerId
            updatedGameRoom.GameState.CurrentPlayerId = updatedGameRoom.GameState.TurnOwnerId;
            updatedGameRoom.GameState.CurrentQuestionId = null;
            updatedGameRoom.GameState.PlayersAnswered.Clear();
            updatedGameRoom.GameState.PlayerAnswers.Clear();
            updatedGameRoom.GameState.TurnStreak = 0;
            updatedGameRoom.GameState.TurnStartTime = DateTime.UtcNow;

            _storage.UpdateGameRoom(updatedGameRoom);

            _ = Task.Run(async () => await UpdateGameStateInDatabaseAsync(gameCode, selectingQuestionStateId));

            var currentStateName = _gameStateMapping.GetStateTitleById(selectingQuestionStateId);

            // ✅ TurnStarted WITHOUT PlayerContinues
            await _hubContext.Clients.Group(gameCode).SendAsync("TurnStarted", new
            {
                CurrentPlayerId = newTurnOwner.Id,
                CurrentPlayerName = newTurnOwner.Name,
                TimeLimit = QuestionSelectionDuration,
                Duration = QuestionSelectionDuration,
                Phase = currentStateName ?? "",
                Index = newTurnOwner.Id
            });

            _logger.LogInformation($"StartNewTurn: Started new turn for {newTurnOwner.Name} (TurnOwner={newTurnOwner.Id}) in game {gameCode}");
            
            // Minimal logging
            _minimalLogger.LogInfo("GameStateService", "StartNewTurn", newTurnOwner.Id, 
                input: new { gameCode }, 
                output: new { playerId = newTurnOwner.Id, playerName = newTurnOwner.Name }, 
                action: $"New turn started for {newTurnOwner.Name}", 
                executionTimeMs: stopwatch.Elapsed.TotalMilliseconds);

            stopwatch.Stop();
            return true;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, $"Exception in StartNewTurn for game {gameCode}");
            _minimalLogger.LogError("GameStateService", "StartNewTurn", null, 
                new { gameCode }, 
                ex.Message);
            throw;
        }
    }


    public async Task<bool> ContinuePlayerTurn(string gameCode, string playerId)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var gameRoom = _storage.GetGameRoom(gameCode);
            if (gameRoom == null || gameRoom.Status != GameStatus.InProgress)
            {
                _minimalLogger.LogError("GameStateService", "ContinuePlayerTurn", null, 
                    new { gameCode }, 
                    "Game room not found or not in progress");
                stopwatch.Stop();
                return false;
            }

            var player = gameRoom.Players.FirstOrDefault(p => p.Id == playerId);
            if (player == null)
            {
                _minimalLogger.LogError("GameStateService", "ContinuePlayerTurn", null, 
                    new { gameCode, playerId }, 
                    "Player not found");
                stopwatch.Stop();
                return false;
            }

            // Check if game should end (all questions used up)
            var gameEnded = await CheckAndHandleGameEnd(gameCode);
            if (gameEnded)
            {
                _minimalLogger.LogSimple("GameStateService", "ContinuePlayerTurn", null, 
                    $"Game {gameCode} ended (all questions used)", stopwatch.Elapsed.TotalMilliseconds);
                stopwatch.Stop();
                return false; // Game end event already sent
            }

            // Notify clients to cancel all timers
            await _hubContext.Clients.Group(gameCode).SendAsync("AllTimersCancelled");

            // Reset game state for new question using database state ID
            var selectingQuestionStateId = _gameStateMapping.GetSelectingQuestionStateId();
            gameRoom.GameState.CurrentGameStateId = selectingQuestionStateId;
            gameRoom.GameState.CurrentPhase = TurnPhase.SelectingQuestion; // Keep for backward compatibility
            gameRoom.GameState.CurrentQuestionId = null;
            gameRoom.GameState.PlayersAnswered.Clear();
            gameRoom.GameState.PlayerAnswers.Clear();
            gameRoom.GameState.CurrentPlayerId = playerId; // Keep same player
            gameRoom.GameState.TurnStartTime = DateTime.UtcNow; // Track when question selection started
            _storage.UpdateGameRoom(gameRoom);
            
            // Update database state
            _ = Task.Run(async () => await UpdateGameStateInDatabaseAsync(gameCode, selectingQuestionStateId));

            // Get current state name for Phase property
            var currentStateName = _gameStateMapping.GetStateTitleById(selectingQuestionStateId);

            await SendGameRoomUpdate(gameCode);

            // Notify all players that the same player continues with duration (client handles countdown and timeout)
            await _hubContext.Clients.Group(gameCode).SendAsync("TurnStarted", new
            {
                CurrentPlayerId = playerId,
                CurrentPlayerName = player.Name,
                TimeLimit = QuestionSelectionDuration,
                Duration = QuestionSelectionDuration, // Duration in seconds for client timer
                Phase = currentStateName ?? "",
                Index = playerId,
                PlayerContinues = true,
                ContinuingPlayerName = player.Name
            });

            _logger.LogInformation($"Player {player.Name} continues their turn in game {gameCode}");
            
            _minimalLogger.LogInfo("GameStateService", "ContinuePlayerTurn", playerId, 
                input: new { gameCode }, 
                output: new { playerId, playerName = player.Name }, 
                action: "Player continues turn", 
                executionTimeMs: stopwatch.Elapsed.TotalMilliseconds);
            
            stopwatch.Stop();
            return true;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _minimalLogger.LogError("GameStateService", "ContinuePlayerTurn", null, 
                new { gameCode, playerId }, 
                ex.Message);
            throw;
        }
    }

    public async Task<bool> StartAnsweringPhase(string gameCode, int questionId)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var gameRoom = _storage.GetGameRoom(gameCode);
            var selectingQuestionStateId = _gameStateMapping.GetSelectingQuestionStateId();

            var question = await _questionService.GetQuestionByIdAsync(questionId);
            if (question == null)
            {
                _minimalLogger.LogError("GameStateService", "StartAnsweringPhase", null, 
                    new { gameCode, questionId }, 
                    "Question not found");
                stopwatch.Stop();
                return false;
            }

        // Notify clients to cancel question selection timer
        var stateInfo15 = GetEventStateInfo(gameCode);
        await _hubContext.Clients.Group(gameCode).SendAsync("TimerCancelled", new
        {
            Type = "QuestionSelection",
            PlayerId = gameRoom.GameState.CurrentPlayerId,
            Phase = stateInfo15.Phase,
            Index = gameRoom.GameState.TurnOwnerId  
        });

        // Mark question as used
        _questionService.MarkQuestionAsUsed(questionId, gameCode);
        
        // Trigger sync for question usage
        if (_syncService != null)
        {
            _ = Task.Run(async () => await _syncService.HandleDataChangeAsync(gameCode, "question_used"));
        }

        // Update game state using database state ID
        // First set to "Question Selected" (ID 9), then immediately to "Waiting for Answer" (ID 10)
        var questionSelectedStateId = _gameStateMapping.GetQuestionSelectedStateId();
        gameRoom.GameState.CurrentGameStateId = questionSelectedStateId; // Question selected
        gameRoom.GameState.CurrentPhase = TurnPhase.AnsweringQuestion; // Keep for backward compatibility
        gameRoom.GameState.CurrentQuestionId = questionId;
        gameRoom.GameState.QuestionStartTime = DateTime.UtcNow;
        
        // Update database state
        _ = Task.Run(async () => await UpdateGameStateInDatabaseAsync(gameCode, questionSelectedStateId));
        gameRoom.GameState.PlayersAnswered.Clear();
        gameRoom.GameState.PlayerAnswers.Clear();
        _storage.UpdateGameRoom(gameRoom);

        // Notify all players about the selected question
        var questionForClients = new
        {
            Id = question.Id,
            CategoryId = question.CategoryId,
            Question = question.Question,
            Answers = question.Answers.Select(a => new { Id = a.Id, Text = a.Text, IsCorrect = a.IsCorrect }).ToList(),
            CorrectAnswerIndex = question.CorrectAnswerIndex,
            Points = question.Points,
            IsUsed = true // Question is being used now
        };

        // Transition to "Waiting for Answer" state (ID 10) when question is ready for answering
        var answeringQuestionStateId = _gameStateMapping.GetAnsweringQuestionStateId();
        gameRoom.GameState.CurrentGameStateId = answeringQuestionStateId;
        _storage.UpdateGameRoom(gameRoom);

            // Update database state
        _ = Task.Run(async () => await UpdateGameStateInDatabaseAsync(gameCode, answeringQuestionStateId));

        var existingGameRoom = await _gameService.GetGameStatusAsync(gameCode);


        var currentStateName = existingGameRoom.GameState.CurrentGameStateId.HasValue
                                    ? _gameStateMapping.GetStateTitleById(existingGameRoom.GameState.CurrentGameStateId.Value)
                                    : null;

            // Send question with duration for client timer
        await _hubContext.Clients.Group(gameCode).SendAsync("QuestionSelected", new
        {
            questionForClients.Id,
            questionForClients.CategoryId,
            questionForClients.Question,
            questionForClients.Answers,
            questionForClients.CorrectAnswerIndex,
            questionForClients.Points,
            questionForClients.IsUsed,
            Duration = AnswerPhaseDuration,
            Phase = currentStateName ?? "",// Duration in seconds for first player to answer
            CurrentPlayerId = gameRoom.GameState.CurrentPlayerId,
            Delay = 2,
            Index = gameRoom.GameState.CurrentPlayerId
        });

        _logger.LogInformation($"Started answering phase for question {questionId} in game {gameCode}");
        
        _minimalLogger.LogInfo("GameStateService", "StartAnsweringPhase", null, 
            input: new { gameCode, questionId }, 
            output: new { questionId, points = question.Points }, 
            action: "Answering phase started", 
            executionTimeMs: stopwatch.Elapsed.TotalMilliseconds);
        
        stopwatch.Stop();
        return true;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _minimalLogger.LogError("GameStateService", "StartAnsweringPhase", null, 
                new { gameCode, questionId }, 
                ex.Message);
            throw;
        }
    }

    public async Task<bool> ProcessAnswer(string gameCode, string playerId, int answerIndex)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var gameRoom = _storage.GetGameRoom(gameCode);
            if (gameRoom == null || gameRoom.GameState.CurrentQuestionId == null)
            {
                _minimalLogger.LogError("GameStateService", "ProcessAnswer", null, 
                    new { gameCode }, 
                    "Game room not found or no active question");
                stopwatch.Stop();
                return false;
            }

            var question = await _questionService.GetQuestionByIdAsync(gameRoom.GameState.CurrentQuestionId.Value);
            if (question == null)
            {
                _minimalLogger.LogError("GameStateService", "ProcessAnswer", null, 
                    new { gameCode, questionId = gameRoom.GameState.CurrentQuestionId }, 
                    "Question not found");
                stopwatch.Stop();
                return false;
            }

            var player = gameRoom.Players.FirstOrDefault(p => p.Id == playerId);
            if (player == null)
            {
                _minimalLogger.LogError("GameStateService", "ProcessAnswer", null, 
                    new { gameCode, playerId }, 
                    "Player not found");
                stopwatch.Stop();
                return false;
            }

        // Notify clients to cancel answer timer
        var stateInfo16 = GetEventStateInfo(gameCode);
        await _hubContext.Clients.Group(gameCode).SendAsync("TimerCancelled", new
        {
            Type = "Answer",
            PlayerId = playerId,
            Phase = stateInfo16.Phase,
            Index = gameRoom.GameState.TurnOwnerId
        });

        // Update state to "Answer Submitted" (ID 11)
        var answerSubmittedStateId = _gameStateMapping.GetAnswerSubmittedStateId();
        gameRoom.GameState.CurrentGameStateId = answerSubmittedStateId;
        
        // Update database state
        _ = Task.Run(async () => await UpdateGameStateInDatabaseAsync(gameCode, answerSubmittedStateId));

        // Record the answer
        gameRoom.GameState.PlayersAnswered.Add(playerId);
        gameRoom.GameState.PlayerAnswers[playerId] = answerIndex;
        
        // Also store in AllPlayerAnswers for sync purposes
        var questionId = gameRoom.GameState.CurrentQuestionId.Value;
        if (!gameRoom.GameState.AllPlayerAnswers.ContainsKey(questionId))
        {
            gameRoom.GameState.AllPlayerAnswers[questionId] = new Dictionary<string, int>();
        }
        gameRoom.GameState.AllPlayerAnswers[questionId][playerId] = answerIndex;
        
        var isCorrect = answerIndex == question.CorrectAnswerIndex;

        var nextPlayer = GetNextAvailablePlayerToAnswer(gameRoom, playerId);

        // Notify all players about the answer
        var stateInfo3 = GetEventStateInfo(gameCode);
        await _hubContext.Clients.Group(gameCode).SendAsync("PlayerAnswered", new
        {
            PlayerId = playerId,
            PlayerName = player.Name,
            IsCorrect = isCorrect,
            Message = isCorrect
                ? $"{player.Name} answered correctly! ✓ (+{question.Points} points)"
                : $"{player.Name} answered incorrectly ✗",
            NextPlayerId = nextPlayer?.Id,
            NextPlayerName = nextPlayer?.Name,
            Phase = stateInfo3.Phase,
            Index = gameRoom.GameState.TurnOwnerId
        });

        await Task.Delay(UIFeedbackDelay * 1000);

            // Award points if correct
        //if (isCorrect)
        //{
        //    var oldScore = player.Score;
        //    await _playerService.UpdatePlayerScoreAsync(playerId, question.Points);
        //    _logger.LogInformation($"Player {player.Name} answered correctly and earned {question.Points} points. Score: {oldScore} -> {player.Score}");
        //}

        // In ProcessAnswer method, after isCorrect check:
        if (isCorrect)
        {
            var oldScore = player.Score;
            await _playerService.UpdatePlayerScoreAsync(playerId, question.Points);
            _logger.LogInformation($"Player {player.Name} answered correctly and earned {question.Points} points. Score: {oldScore} -> {player.Score}");
            
            // ✅ CHECK IF PLAYER IS TURN OWNER
            if (playerId == gameRoom.GameState.TurnOwnerId)
            {
                // Turn owner answered correctly - increment streak and continue
                gameRoom.GameState.TurnStreak++;
                _storage.UpdateGameRoom(gameRoom);
                
                _logger.LogInformation($"Turn owner {player.Name} answered correctly. Streak: {gameRoom.GameState.TurnStreak}");
                
                // Show correct answer reveal
                var stateInfo = GetEventStateInfo(gameCode);
                await _hubContext.Clients.Group(gameCode).SendAsync("CorrectAnswerRevealed", new
                {
                    Question = question.Question,
                    CorrectAnswerIndex = question.CorrectAnswerIndex,
                    CorrectAnswer = question.Answers[question.CorrectAnswerIndex].Text,
                    CorrectPlayerName = player.Name,
                    Points = question.Points,
                    Streak = gameRoom.GameState.TurnStreak, // ✅ Include streak
                    Phase = "Waiting for Question Selection",
                    Index = gameRoom.GameState.TurnOwnerId
                });
                
                // // Wait for UI feedback
                // await Task.Delay(UIFeedbackDelay * 1000);
                
                // Continue turn owner's turn
                await ContinuePlayerTurn(gameCode, playerId);
            }
            else
            {
                // Non-turn-owner answered correctly - end question and advance turn
                var stateInfo2 = GetEventStateInfo(gameCode);
                await _hubContext.Clients.Group(gameCode).SendAsync("CorrectAnswerRevealed", new
                {
                    Question = question.Question,
                    CorrectAnswerIndex = question.CorrectAnswerIndex,
                    CorrectAnswer = question.Answers[question.CorrectAnswerIndex].Text,
                    CorrectPlayerName = player.Name,
                    Points = question.Points,
                    Phase = "Waiting for Question Selection",
                    Index = gameRoom.GameState.TurnOwnerId
                });
                
                await EndQuestion(gameCode);
            }
        }

        _storage.UpdateGameRoom(gameRoom);
        
        // Trigger sync for player answer
        if (_syncService != null)
        {
            _ = Task.Run(async () => await _syncService.HandleDataChangeAsync(gameCode, "player_answered"));
        }

        // Compute next player to answer (if any)

        // Update state to "Evaluating Answer" (ID 12)
        var evaluatingAnswerStateId = _gameStateMapping.GetEvaluatingAnswerStateId();
        gameRoom.GameState.CurrentGameStateId = evaluatingAnswerStateId;
        _storage.UpdateGameRoom(gameRoom);
        
        // Update database state
        _ = Task.Run(async () => await UpdateGameStateInDatabaseAsync(gameCode, evaluatingAnswerStateId));

        // If correct answer, immediately show the correct answer to all players
        if (isCorrect)
        {
            var stateInfo4 = GetEventStateInfo(gameCode);
            await _hubContext.Clients.Group(gameCode).SendAsync("CorrectAnswerRevealed", new
            {
                Question = question.Question,
                CorrectAnswerIndex = question.CorrectAnswerIndex,
                CorrectAnswer = question.Answers[question.CorrectAnswerIndex].Text,
                CorrectPlayerName = player.Name,
                Points = question.Points,
                Phase = "Waiting for Question Selection",
                Index = gameRoom.GameState.TurnOwnerId
            });
        }

        // Update state to "Showing Message" (ID 13) before delay
        var showingMessageStateId = _gameStateMapping.GetShowingMessageStateId();
        gameRoom.GameState.CurrentGameStateId = showingMessageStateId;
        _storage.UpdateGameRoom(gameRoom);
        
        // Update database state
        _ = Task.Run(async () => await UpdateGameStateInDatabaseAsync(gameCode, showingMessageStateId));

        // Wait a moment for UI feedback
        await Task.Delay(UIFeedbackDelay * 1000);

        if (isCorrect)
        {
            // Player answered correctly - end question, rotation handled by EndQuestion/StartNewTurn
            await EndQuestion(gameCode);
        }
        else
        {
            // Move to next player or end question
            await MoveToNextPlayerOrEndQuestion(gameCode);
        }

        _minimalLogger.LogInfo("GameStateService", "ProcessAnswer", playerId, 
            input: new { gameCode, answerIndex }, 
            output: new { isCorrect, points = question.Points }, 
            action: isCorrect ? "Answer processed (Correct)" : "Answer processed (Incorrect)", 
            executionTimeMs: stopwatch.Elapsed.TotalMilliseconds);
        
        stopwatch.Stop();
        return true;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _minimalLogger.LogError("GameStateService", "ProcessAnswer", null, 
                new { gameCode, playerId, answerIndex }, 
                ex.Message);
            throw;
        }
    }

    public async Task<bool> ProcessTimeoutAsIncorrectAnswer(string gameCode, string playerId)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null || gameRoom.GameState.CurrentQuestionId == null)
        {
            return false;
        }

        var question = await _questionService.GetQuestionByIdAsync(gameRoom.GameState.CurrentQuestionId.Value);
        if (question == null)
        {
            return false;
        }

        var player = gameRoom.Players.FirstOrDefault(p => p.Id == playerId);
        if (player == null)
        {
            return false;
        }

        // Skip if player already answered
        if (gameRoom.GameState.PlayersAnswered.Contains(playerId))
        {
            return false;
        }

        // Record the timeout as an answer with -1 (indicating timeout)
        gameRoom.GameState.PlayersAnswered.Add(playerId);
        gameRoom.GameState.PlayerAnswers[playerId] = -1;
        
        // Also store in AllPlayerAnswers for sync purposes
        var questionId = gameRoom.GameState.CurrentQuestionId.Value;
        if (!gameRoom.GameState.AllPlayerAnswers.ContainsKey(questionId))
        {
            gameRoom.GameState.AllPlayerAnswers[questionId] = new Dictionary<string, int>();
        }
        gameRoom.GameState.AllPlayerAnswers[questionId][playerId] = -1;
        
        _storage.UpdateGameRoom(gameRoom);
        
        // Trigger sync for player answer (timeout)
        if (_syncService != null)
        {
            _ = Task.Run(async () => await _syncService.HandleDataChangeAsync(gameCode, "player_answered"));
        }

        // Compute next player to answer (if any)
        var nextPlayer = GetNextAvailablePlayerToAnswer(gameRoom, playerId);

        // Notify all players about the timeout (treat as incorrect answer)
        var stateInfo5 = GetEventStateInfo(gameCode);
        await _hubContext.Clients.Group(gameCode).SendAsync("PlayerAnswered", new
        {
            PlayerId = playerId,
            PlayerName = player.Name,
            IsCorrect = false,
            Message = $"{player.Name} timed out ⏰ (treated as incorrect)",
            NextPlayerId = nextPlayer?.Id,
            NextPlayerName = nextPlayer?.Name,
            Phase = stateInfo5.Phase,
            Index = gameRoom.GameState.TurnOwnerId
        });

        // Wait a moment for UI feedback (same as incorrect answers)
        await Task.Delay(UIFeedbackDelay * 1000);

        _logger.LogInformation($"Moving to next player or ending question after timeout for player {playerId} in game {gameCode}");

        // Move to next player or end question (same logic as incorrect answers)
        await MoveToNextPlayerOrEndQuestion(gameCode);

        _logger.LogInformation($"Completed timeout handling for player {playerId} in game {gameCode}");

        return true;
    }

    public async Task<bool> HandleQuestionSelectionTimeout(string gameCode, string playerId)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null)
        {
            return false;
        }

        // Verify this is still the current player's turn
        if (gameRoom.GameState.TurnOwnerId != playerId)
        {
            _logger.LogInformation($"Question selection timeout for player {playerId} but turn has already changed");
            return false;
        }

        // Check if player has already selected a question
        if (gameRoom.GameState.CurrentQuestionId.HasValue)
        {
            _logger.LogInformation($"Question selection timeout for player {playerId} but question already selected");
            return false;
        }

        _logger.LogInformation($"Handling question selection timeout for player {playerId} in game {gameCode}");

        // Notify all players about the timeout
        var stateInfo6 = GetEventStateInfo(gameCode);
        await _hubContext.Clients.Group(gameCode).SendAsync("PlayerTimedOut", new
        {
            PlayerId = playerId,
            Type = "QuestionSelection",
            Message = $"Player timed out during question selection",
            Phase = stateInfo6.Phase,
            Index = gameRoom.GameState.TurnOwnerId
        });

        // Advance to next player
        var success = await StartNewTurn(gameCode);
        if (success)
        {
            _logger.LogInformation($"Successfully advanced to next turn after question selection timeout in game {gameCode}");
        }
        else
        {
            _logger.LogWarning($"Failed to advance to next turn after question selection timeout in game {gameCode}");
        }

        return success;
    }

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
            _logger.LogWarning($"GetNextAvailablePlayerToAnswer: Current player {currentPlayerId} not found in active players in game {gameRoom.Code}");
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
                _logger.LogInformation($"GetNextAvailablePlayerToAnswer: Found {candidate.Name} (ID: {candidate.Id}) in game {gameRoom.Code}");
                return candidate;
            }
        }

        _logger.LogInformation($"GetNextAvailablePlayerToAnswer: All active players have answered in game {gameRoom.Code}");
        return null; // All active players have answered
    }

    public async Task<bool> EndQuestion(string gameCode)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null || gameRoom.GameState.CurrentQuestionId == null)
            return false;

        var question = await _questionService.GetQuestionByIdAsync(gameRoom.GameState.CurrentQuestionId.Value);
        if (question == null)
            return false;

        // Cancel all timers for this question
        await _hubContext.Clients.Group(gameCode).SendAsync("AllTimersCancelled");

        // Build results payload
        var results = new
        {
            Question = question.Question,
            CorrectAnswerIndex = question.CorrectAnswerIndex,
            CorrectAnswer = question.Answers[question.CorrectAnswerIndex].Text,
            PlayerAnswers = gameRoom.GameState.PlayerAnswers.Select(pa => new
            {
                PlayerId = pa.Key,
                PlayerName = gameRoom.Players.FirstOrDefault(p => p.Id == pa.Key)?.Name,
                AnswerIndex = pa.Value,
                AnswerText = pa.Value >= 0 ? question.Answers[pa.Value].Text : "No answer",
                IsCorrect = pa.Value == question.CorrectAnswerIndex
            }).ToList(),
            UpdatedScores = gameRoom.Players.Select(p => new
            {
                PlayerId = p.Id,
                PlayerName = p.Name,
                Score = p.Score
            }).ToList(),
            NoOneAnsweredCorrectly = !gameRoom.GameState.PlayerAnswers.Values.Any(answer => answer == question.CorrectAnswerIndex)
        };

        gameRoom.GameState.TurnStreak = 0;
        _storage.UpdateGameRoom(gameRoom);

        // Send final result for this question
        var stateInfo7 = GetEventStateInfo(gameCode);
        var currentPlayer = await _gameService.GetCurrentPlayerAsync(gameCode);
        var resultsWithState = new
        {
            results.Question,
            results.CorrectAnswerIndex,
            results.CorrectAnswer,
            results.PlayerAnswers,
            results.UpdatedScores,
            results.NoOneAnsweredCorrectly,
            CurrentPlayer = currentPlayer,
            Phase = stateInfo7.Phase,
            Index = stateInfo7.Index
        };
        await _hubContext.Clients.Group(gameCode).SendAsync("QuestionEnded", resultsWithState);

        // Send GameRoomUpdated / full state so UI can refresh scores & questions
        await SendGameRoomUpdate(gameCode);

        // Wait for results to be displayed (configurable delay)
        await Task.Delay(QuestionEndDelay * 1000);

        // ✅ Always start new turn (advance in fixed rotation)
        await StartNewTurn(gameCode);

        return true;
    }


    public async Task HandlePlayerDisconnection(string gameCode, string playerId)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null)
        {
            return;
        }

        var player = gameRoom.Players.FirstOrDefault(p => p.Id == playerId);
        if (player == null)
        {
            return;
        }

        _logger.LogInformation($"Handling disconnection of player {player.Name} in game {gameCode}");

        // Mark disconnection time
        player.LastActivity = DateTime.UtcNow;

        // Handle based on game status
        if (gameRoom.Status == GameStatus.Waiting)
        {
            // In waiting room: Remove player completely
            _logger.LogInformation($"Removing player {player.Name} from waiting room {gameCode}");
            
            // Notify clients to cancel any timers for this player
            await _hubContext.Clients.Group(gameCode).SendAsync("TimerCancelled", new
            {
                Type = "QuestionSelection",
                PlayerId = playerId
            });
            await _hubContext.Clients.Group(gameCode).SendAsync("TimerCancelled", new
            {
                Type = "Answer",
                PlayerId = playerId
            });
            
            gameRoom.Players.Remove(player);
            _storage.RemovePlayer(playerId);
            _storage.UpdateGameRoom(gameRoom);
            
            // Notify other players
            await _hubContext.Clients.Group(gameCode).SendAsync("PlayerLeft", player);
            
            // Sync to database
            if (_syncService != null)
            {
                _ = Task.Run(async () => await _syncService.HandleDataChangeAsync(gameCode, "player_left"
                ));
            }

            _logger.LogInformation($"Player {player.Name} removed from game {gameCode}. Players remaining: {gameRoom.Players.Count}");
            
            // Check if creator left - assign new creator if other players exist
            if (player.IsCreator)
            {
                if (gameRoom.Players.Count > 0)
                {
                    // Assign the next player (by JoinOrder) as the new creator
                    var newCreator = gameRoom.Players.OrderBy(p => p.JoinOrder).First();
                    newCreator.IsCreator = true;
                    gameRoom.CreatorId = newCreator.Id;
                    _storage.UpdatePlayer(newCreator);
                    _storage.UpdateGameRoom(gameRoom);
                    
                    _logger.LogInformation($"Creator left waiting room {gameCode}, assigned new creator: {newCreator.Name} (ID: {newCreator.Id})");
                    
                    // Notify all players about the new creator
                    var stateInfo12 = GetEventStateInfo(gameCode);
                    await _hubContext.Clients.Group(gameCode).SendAsync("CreatorChanged", new
                    {
                        GameCode = gameCode,
                        NewCreatorId = newCreator.Id,
                        NewCreatorName = newCreator.Name,
                        Reason = "Previous creator left the game",
                        Timestamp = DateTime.UtcNow,
                        Phase = stateInfo12.Phase,
                        Index = gameRoom.GameState.TurnOwnerId
                    });
                    
                    // Send updated game room to reflect the new creator
                    await SendGameRoomUpdate(gameCode);
                }
                else
                {
                    // No players left, cancel the game
                    _logger.LogInformation($"Creator left waiting room {gameCode} and no players remaining, cancelling game");
                    var stateInfo13 = GetEventStateInfo(gameCode);
                    await _hubContext.Clients.Group(gameCode).SendAsync("GameCancelled", new
                    {
                        GameCode = gameCode,
                        Reason = "Creator left the game and no players remaining",
                        Timestamp = DateTime.UtcNow,
                        Phase = stateInfo13.Phase,
                        Index = gameRoom.GameState.TurnOwnerId
                    });
                    _storage.RemoveGameRoom(gameCode);
                }
            }
        }
        else if (gameRoom.Status == GameStatus.InProgress)
        {
            // In active game: Mark as disconnected, don't remove
            _logger.LogInformation($"Marking player {player.Name} as disconnected in active game {gameCode}");
            
            // Notify clients to cancel any timers for this player
            try
            {
                var stateInfo14 = GetEventStateInfo(gameCode);
                await _hubContext.Clients.Group(gameCode).SendAsync("TimerCancelled", new
                {
                    Type = "QuestionSelection",
                    PlayerId = playerId,
                    Phase = stateInfo14.Phase,
                    Index = gameRoom.GameState.TurnOwnerId
                });
                await _hubContext.Clients.Group(gameCode).SendAsync("TimerCancelled", new
                {
                    Type = "Answer",
                    PlayerId = playerId,
                    Phase = stateInfo14.Phase,
                    Index = gameRoom.GameState.TurnOwnerId
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error sending TimerCancelled events for player {playerId} in game {gameCode}");
            }
            
            player.Status = PlayerStatus.Disconnected;
            _storage.UpdatePlayer(player);
            _storage.UpdateGameRoom(gameRoom);
            
            // Immediately notify ALL clients in the game group about the disconnection
            // This ensures all players see the disconnection status in real-time
            try
            {
                await _hubContext.Clients.Group(gameCode).SendAsync("PlayerDisconnected", player);
                _logger.LogInformation($"Successfully sent PlayerDisconnected event to all clients in game {gameCode} for player {player.Name} (ID: {player.Id})");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error sending PlayerDisconnected event for player {playerId} in game {gameCode}");
                // Continue even if event sending fails - we still need to update game state
            }
            
            // Update game room for all clients to reflect the disconnected status
            try
            {
                await SendGameRoomUpdate(gameCode);
                _logger.LogInformation($"Successfully sent GameRoomUpdated event after player {player.Name} disconnected");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error sending GameRoomUpdated event after player {playerId} disconnected in game {gameCode}");
            }
            
            // Check if this affects current turn
            if (gameRoom.GameState.CurrentPlayerId == playerId)
            {
                _logger.LogInformation($"Current player {player.Name} disconnected, handling turn skip");
                
                // Handle based on current phase
                var selectingQuestionStateId = _gameStateMapping.GetSelectingQuestionStateId();
                var answeringQuestionStateId = _gameStateMapping.GetAnsweringQuestionStateId();
                
                if (gameRoom.GameState.CurrentGameStateId == selectingQuestionStateId)
                {
                    await HandleQuestionSelectionTimeout(gameCode, playerId);
                }
                else if (gameRoom.GameState.CurrentGameStateId == answeringQuestionStateId || 
                         gameRoom.GameState.CurrentGameStateId == _gameStateMapping.GetQuestionSelectedStateId())
                {
                    // Player was answering or waiting to answer
                    if (!gameRoom.GameState.PlayersAnswered.Contains(playerId))
                    {
                        // Mark as timed out and continue
                        gameRoom.GameState.PlayersAnswered.Add(playerId);
                        gameRoom.GameState.PlayerAnswers[playerId] = -1;
                        
                        // Also store in AllPlayerAnswers for sync purposes
                        var questionId = gameRoom.GameState.CurrentQuestionId!.Value;
                        if (!gameRoom.GameState.AllPlayerAnswers.ContainsKey(questionId))
                        {
                            gameRoom.GameState.AllPlayerAnswers[questionId] = new Dictionary<string, int>();
                        }
                        gameRoom.GameState.AllPlayerAnswers[questionId][playerId] = -1;
                        
                        _storage.UpdateGameRoom(gameRoom);
                        
                        // Trigger sync for player answer (disconnection timeout)
                        if (_syncService != null)
                        {
                            _ = Task.Run(async () => await _syncService.HandleDataChangeAsync(gameCode, "player_answered"));
                        }

                        await MoveToNextPlayerOrEndQuestion(gameCode);
                    }
                }
            }
            
            // Check if all active players are disconnected
            var activePlayers = gameRoom.Players.Where(p => p.Status != PlayerStatus.Disconnected).ToList();
            if (activePlayers.Count == 0)
            {
                _logger.LogInformation($"All players disconnected from game {gameCode}, marking for cleanup");
                // Game will be cleaned up by ConnectionMonitorService
            }
        }
        else if (gameRoom.Status == GameStatus.Ended)
        {
            // Game already ended, just remove the player
            _logger.LogInformation($"Removing player {player.Name} from ended game {gameCode}");
            gameRoom.Players.Remove(player);
            _storage.RemovePlayer(playerId);
            _storage.UpdateGameRoom(gameRoom);
        }
    }

    private async Task SendGameRoomUpdate(string gameCode)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null) return;
        
        var gameRoomDto = await MapToGameRoomDtoAsync(gameRoom);
        var currentPlayer = await _gameService.GetCurrentPlayerAsync(gameCode);
        var categoriesWithQuestions = await GetCategoriesWithQuestionsAsync(gameRoom.SelectedCategories, gameCode);
        
        var stateInfo11 = GetEventStateInfo(gameCode);
        await _hubContext.Clients.Group(gameCode).SendAsync("GameRoomUpdated", new
        {
            GameRoom = gameRoomDto,
            CurrentPlayer = currentPlayer,
            CategoriesWithQuestions = categoriesWithQuestions,
            PausedDuration = ReadingTimeDuration,
            Phase = stateInfo11.Phase,
            Index = gameRoom.GameState.TurnOwnerId
        });
    }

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

        _logger.LogInformation($"MoveToNextPlayerOrEndQuestion: {answeredCount} answered, {activePlayers.Count} active players in game {gameCode}");

        if (answeredCount >= activePlayers.Count)
        {
            // All active players have answered, end the question
            _logger.LogInformation($"All active players answered, ending question in game {gameCode}");
            await EndQuestion(gameCode);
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
                gameRoom.GameState.CurrentPhase = TurnPhase.AnsweringQuestion; // Keep for backward compatibility
                
                // Update database state
                _ = Task.Run(async () => await UpdateGameStateInDatabaseAsync(gameCode, answeringQuestionStateId));
                
                // Update QuestionStartTime to track when this player's answer turn starts
                gameRoom.GameState.QuestionStartTime = DateTime.UtcNow;
                gameRoom.GameState.CurrentPlayerId = nextPlayer.Id;
                _storage.UpdateGameRoom(gameRoom);

                _logger.LogInformation($"Updated game state - CurrentPlayerId: {nextPlayer.Id}, CurrentGameStateId: {gameRoom.GameState.CurrentGameStateId}");

                // Notify that it's the next player's turn with duration (client handles countdown)
                var stateInfo8 = GetEventStateInfo(gameCode);
                await _hubContext.Clients.Group(gameCode).SendAsync("NextPlayerTurn", new
                {
                    PlayerId = nextPlayer.Id,
                    PlayerName = nextPlayer.Name,
                    TimeLimit = AnswerPhaseDuration,
                    Duration = AnswerPhaseDuration, // Duration in seconds for client timer
                    Phase = stateInfo8.Phase,
                    Index = gameRoom.GameState.CurrentPlayerId
                });
                
                _logger.LogInformation($"Sent NextPlayerTurn event for player {nextPlayer.Name} in game {gameCode}");

                // Give the next player time to read the question before starting the timer
                await Task.Delay(ReadingTimeDuration * 1000);

                // Update QuestionStartTime after reading time (when timer actually starts)
                gameRoom = _storage.GetGameRoom(gameCode);
                if (gameRoom != null && gameRoom.GameState.CurrentPlayerId == nextPlayer.Id)
                {
                    gameRoom.GameState.QuestionStartTime = DateTime.UtcNow;
                    _storage.UpdateGameRoom(gameRoom);
                }

                // Client will handle timeout and call NotifyPlayerTimeout when timer expires
            }
            else
            {
                // No more active players available, end question
                _logger.LogInformation($"No more active players available, ending question in game {gameCode}");
                await EndQuestion(gameCode);
            }
        }
    }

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
            _logger.LogWarning($"GetNextPlayerToAnswer: Last answered player {lastAnsweredPlayer} not found in active players in game {gameRoom.Code}");
            // Last answered player is disconnected, start from the first active player who hasn't answered
            var firstAvailable = activePlayers.FirstOrDefault(p => !gameRoom.GameState.PlayersAnswered.Contains(p.Id));
            if (firstAvailable != null)
            {
                _logger.LogInformation($"GetNextPlayerToAnswer: Found first available active player {firstAvailable.Name} (ID: {firstAvailable.Id})");
                return firstAvailable;
            }
            return null;
        }

        _logger.LogInformation($"GetNextPlayerToAnswer: Last answered at index {lastAnsweredIndex}, checking {activePlayers.Count} active players, Players answered: {gameRoom.GameState.PlayersAnswered.Count}");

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

        _logger.LogWarning($"GetNextPlayerToAnswer: No available next player found, all active players have answered in game {gameRoom.Code}");
        return null; // All active players have answered
    }

    public async Task<bool> CheckAndHandleGameEnd(string gameCode)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null || gameRoom.Status != GameStatus.InProgress)
        {
            return false;
        }

        // Check if all questions from all selected categories are used up
        var allQuestionsUsed = AreAllQuestionsUsed(gameRoom);
        
        if (allQuestionsUsed)
        {
            await HandleGameEnd(gameCode);
            return true;
        }

        return false;
    }

    private bool AreAllQuestionsUsed(Models.Game.GameRoom gameRoom)
    {
        if (gameRoom.SelectedCategories == null || !gameRoom.SelectedCategories.Any())
        {
            return false;
        }

        // Get all questions from all selected categories
        var allQuestions = new List<Models.Questions.QuestionCard>();
        foreach (var categoryId in gameRoom.SelectedCategories)
        {
            var categoryQuestions = _questionService.GetQuestionsByCategory(categoryId);
            allQuestions.AddRange(categoryQuestions);
        }

        // Check if all questions are used
        return allQuestions.All(q => gameRoom.UsedQuestionIds.Contains(q.Id));
    }

    private async Task HandleGameEnd(string gameCode)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null)
        {
            return;
        }

        _logger.LogInformation($"Game {gameCode} ending - all questions used up");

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

        // Calculate final scores and rankings
        var finalScores = gameRoom.Players
            .OrderByDescending(p => p.Score)
            .ThenBy(p => p.JoinOrder)
            .Select((p, index) => new
            {
                Rank = index + 1,
                PlayerId = p.Id,
                PlayerName = p.Name,
                Score = p.Score,
                IsCreator = p.IsCreator
            })
            .ToList();

        // Determine winner(s)
        var highestScore = finalScores.FirstOrDefault()?.Score ?? 0;
        var winners = finalScores.Where(p => p.Score == highestScore).ToList();

        // Create game end results
        var gameEndResults = new
        {
            GameCode = gameCode,
            GameName = gameRoom.Name,
            FinalScores = finalScores,
            Winners = winners,
            TotalQuestions = gameRoom.UsedQuestionIds.Count,
            GameDuration = DateTime.UtcNow - gameRoom.CreatedAt,
            EndedAt = DateTime.UtcNow
        };

        // Send game end event to all players
        var stateInfo9 = GetEventStateInfo(gameCode);
        var gameEndResultsWithState = new
        {
            gameEndResults.GameCode,
            gameEndResults.GameName,
            gameEndResults.FinalScores,
            gameEndResults.Winners,
            gameEndResults.TotalQuestions,
            gameEndResults.GameDuration,
            gameEndResults.EndedAt,
            Phase = stateInfo9.Phase,
            Index = stateInfo9.Index
        };
        await _hubContext.Clients.Group(gameCode).SendAsync("GameEnded", gameEndResultsWithState);

        // Also send updated game room status
        var currentPlayer = await _gameService.GetCurrentPlayerAsync(gameCode);
        var categoriesWithQuestions = await GetCategoriesWithQuestionsAsync(gameRoom.SelectedCategories, gameCode);
        var gameRoomDto = await MapToGameRoomDtoAsync(gameRoom);
        
        var stateInfo10 = GetEventStateInfo(gameCode);
        await _hubContext.Clients.Group(gameCode).SendAsync("GameRoomUpdated", new
        {
            GameRoom = gameRoomDto,
            CurrentPlayer = currentPlayer,
            CategoriesWithQuestions = categoriesWithQuestions,
            PausedDuration = ReadingTimeDuration,
            Phase = stateInfo10.Phase,
            Index = gameRoom.GameState.TurnOwnerId
        });

        _logger.LogInformation($"Game {gameCode} ended. Winner(s): {string.Join(", ", winners.Select(w => w.PlayerName))}");
    }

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
        var stateInfo17 = GetEventStateInfo(gameCode);
        var gameEndResultsWithState2 = new
        {
            gameEndResults.GameCode,
            gameEndResults.GameName,
            gameEndResults.EndReason,
            gameEndResults.FinalScores,
            gameEndResults.TotalQuestions,
            gameEndResults.GameDuration,
            gameEndResults.EndedAt,
            Phase = stateInfo17.Phase,
            Index = stateInfo17.Index
        };
        await _hubContext.Clients.Group(gameCode).SendAsync("GameEnded", gameEndResultsWithState2);

        _logger.LogInformation($"Game {gameCode} ended due to all players disconnecting");
    }

    private bool CanTransitionTo(Models.Game.GameRoom gameRoom, TurnPhase newPhase)
    {
        var currentStateId = gameRoom.GameState.CurrentGameStateId;
        var selectingQuestionStateId = _gameStateMapping.GetSelectingQuestionStateId();
        var answeringQuestionStateId = _gameStateMapping.GetAnsweringQuestionStateId();
        var questionSelectedStateId = _gameStateMapping.GetQuestionSelectedStateId();

        // Define valid transitions using database state IDs
        return (currentStateId, newPhase) switch
        {
            (var id, TurnPhase.AnsweringQuestion) when id == selectingQuestionStateId => true,
            (var id, TurnPhase.SelectingQuestion) when id == answeringQuestionStateId || id == questionSelectedStateId => true,
            _ => false
        };
    }

    private async Task HandlePhaseTransition(string gameCode, TurnPhase oldPhase, TurnPhase newPhase)
    {
        _logger.LogInformation($"Handling phase transition from {oldPhase} to {newPhase} in game {gameCode}");

        // Notify all players about phase change
        var stateInfo18 = GetEventStateInfo(gameCode);
        await _hubContext.Clients.Group(gameCode).SendAsync("PhaseChanged", new
        {
            OldPhase = oldPhase.ToString(),
            NewPhase = newPhase.ToString(),
            GameCode = gameCode,
            Phase = stateInfo18.Phase,
            Index = stateInfo18.Index
        });
    }

    private async Task RemoveGameAfterGracePeriod(string gameCode)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null)
        {
            return; // Game already removed
        }

        // Check if anyone joined during grace period
        if (gameRoom.Players.Count > 0)
        {
            // Someone joined, cancel grace period
            gameRoom.GracePeriodEndTime = null;
            _storage.UpdateGameRoom(gameRoom);
            _logger.LogInformation($"Game {gameCode} grace period cancelled - players joined");
            return;
        }

        // Check if grace period has expired and we're still in grace period state
        if (gameRoom.GracePeriodEndTime.HasValue && DateTime.UtcNow >= gameRoom.GracePeriodEndTime.Value)
        {
            // Grace period expired, remove the game
            _storage.RemoveGameRoom(gameCode);
            _logger.LogInformation($"Game {gameCode} removed after grace period expired");
        }
    }

    private string GetImageUrl(string? imageFileName)
    {
        if (string.IsNullOrEmpty(imageFileName))
            return string.Empty;
        
        return $"https://www.rockrivals.app{imageFileName}";
    }

    private async Task<Models.DTOs.GameRoomDto> MapToGameRoomDtoAsync(Rock_Rivals_BackEnd.Models.Game.GameRoom gameRoom)
    {
        var categoryDtos = new List<Models.DTOs.CategoryDto>();
        
        // Fetch full category objects for each selected category ID
        foreach (var categoryId in gameRoom.SelectedCategories)
        {
            var category = await _questionService.GetCategoryByIdAsync(categoryId);
            if (category != null)
            {
                var questions = await _questionService.GetQuestionsByCategoryAsync(categoryId);
                categoryDtos.Add(new Models.DTOs.CategoryDto
                {
                    Id = category.Id,
                    Name = category.Name,
                    Description = category.Description,
                    QuestionCount = questions.Count,
                    ImageFileName = category.Image,
                    ImageUrl = GetImageUrl(category.Image)
                });
            }
        }

        return new Models.DTOs.GameRoomDto
        {
            Code = gameRoom.Code,
            Name = gameRoom.Name,
            CreatorId = gameRoom.CreatorId,
            Players = gameRoom.Players.Select(p => new Models.DTOs.PlayerDto
            {
                Id = p.Id,
                Name = p.Name,
                Score = p.Score,
                IsCreator = p.IsCreator,
                JoinOrder = p.JoinOrder,
                Status = p.Status
            }).ToList(),
            Status = gameRoom.Status,
            SelectedCategories = categoryDtos,
            CurrentTurn = gameRoom.CurrentTurn,
            CreatedAt = gameRoom.CreatedAt,
            CurrentPlayerId = gameRoom.GameState.CurrentPlayerId,
            CurrentPhase = gameRoom.GameState.CurrentPhase ?? TurnPhase.SelectingQuestion, // Default to SelectingQuestion if null
            MaxPlayers = gameRoom.MaxPlayers,
            IsPublic = gameRoom.IsPublic
        };
    }

    private async Task<List<object>> GetCategoriesWithQuestionsAsync(List<int> categoryIds, string gameCode)
    {
        var categoriesWithQuestions = new List<object>();
        
        foreach (var categoryId in categoryIds)
        {
            var category = await _questionService.GetCategoryByIdAsync(categoryId);
            if (category != null)
            {
                var questions = await _questionService.GetQuestionsByCategoryAsync(categoryId);
                categoriesWithQuestions.Add(new
                {
                    Id = category.Id,
                    Name = category.Name,
                    Description = category.Description,
                    Image = category.Image,
                    QuestionCount = questions.Count,
                    Questions = questions.Select(q => new
                    {
                        Id = q.Id,
                        CategoryId = q.CategoryId,
                        Question = q.Question,
                        Answers = q.Answers,
                        CorrectAnswerIndex = q.CorrectAnswerIndex,
                        Points = q.Points,
                        IsUsed = _questionService.IsQuestionUsed(q.Id, gameCode)
                    }).ToList()
                });
            }
        }
        
        return categoriesWithQuestions;
    }

    /// <summary>
    /// Updates the game state in the database after updating it in memory.
    /// This ensures the database stays in sync with the in-memory game state.
    /// </summary>
    private async Task UpdateGameStateInDatabaseAsync(string gameCode, int newStateId)
    {
        try
        {
            // Get the database game ID from the game code
            var gameData = await _rockRivalsService.GetGameByCodeAsync(gameCode);
            
            if (gameData != null && gameData.Rows.Count > 0)
            {
                var gameId = Convert.ToInt32(gameData.Rows[0]["id"]);
                
                // Update the database state
                var success = await _rockRivalsService.UpdateGameStatusAsync(gameId, newStateId);
                
                if (success)
                {
                    _logger.LogInformation($"Updated game {gameCode} (DB ID: {gameId}) state to {newStateId} in database");
                }
                else
                {
                    _logger.LogWarning($"Failed to update game {gameCode} (DB ID: {gameId}) state to {newStateId} in database");
                }
            }
            else
            {
                _logger.LogWarning($"Game {gameCode} not found in database, skipping state update");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error updating game state in database for game {gameCode}: {ex.Message}");
            // Don't throw - we don't want to break the game flow if DB update fails
        }
    }
}
