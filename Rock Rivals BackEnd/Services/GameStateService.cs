using Rock_Rivals_BackEnd.Data;
using Rock_Rivals_BackEnd.Enums;
using Rock_Rivals_BackEnd.Services.Interfaces;
using Microsoft.AspNetCore.SignalR;
using Rock_Rivals_BackEnd.Hubs;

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
                           ICacheToDatabaseSyncService? syncService = null)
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
        
        // Initialize game state mapping and timer mapping on startup
        _ = Task.Run(async () => 
        {
            await _gameStateMapping.InitializeAsync();
            await _timerMapping.InitializeAsync();
        });
    }

    public async Task<bool> TransitionToPhase(string gameCode, TurnPhase newPhase)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null || !CanTransitionTo(gameRoom, newPhase))
        {
            return false;
        }

        var oldPhase = gameRoom.GameState.CurrentPhase ?? TurnPhase.SelectingQuestion; // Default to SelectingQuestion if null
        gameRoom.GameState.CurrentPhase = newPhase;
        _storage.UpdateGameRoom(gameRoom);

        _logger.LogInformation($"Game {gameCode} transitioned from {oldPhase} to {newPhase}");

        // Handle phase-specific logic
        await HandlePhaseTransition(gameCode, oldPhase, newPhase);

        return true;
    }

    public async Task<bool> StartFirstTurn(string gameCode)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null || gameRoom.Status != GameStatus.InProgress)
        {
            return false;
        }

        // Notify clients to cancel all timers
        await _hubContext.Clients.Group(gameCode).SendAsync("AllTimersCancelled");

        // Get the current player (should be the creator)
        var currentPlayer = await _gameService.GetCurrentPlayerAsync(gameCode);
        if (currentPlayer == null)
        {
            return false;
        }

        // Transition to question selection phase using database state ID
        var selectingQuestionStateId = _gameStateMapping.GetSelectingQuestionStateId();
        gameRoom.GameState.CurrentGameStateId = selectingQuestionStateId;
        gameRoom.GameState.CurrentPhase = TurnPhase.SelectingQuestion; // Keep for backward compatibility
        gameRoom.GameState.CurrentQuestionId = null;
        gameRoom.GameState.PlayersAnswered.Clear();
        gameRoom.GameState.PlayerAnswers.Clear();
        gameRoom.GameState.TurnStartTime = DateTime.UtcNow; // Track when question selection started
        _storage.UpdateGameRoom(gameRoom);
        
        // Update database state
        _ = Task.Run(async () => await UpdateGameStateInDatabaseAsync(gameCode, selectingQuestionStateId));

        // Notify all players about the first turn with duration (client handles countdown and timeout)
        await _hubContext.Clients.Group(gameCode).SendAsync("TurnStarted", new
        {
            CurrentPlayerId = currentPlayer.Id,
            CurrentPlayerName = currentPlayer.Name,
            TimeLimit = QuestionSelectionDuration,
            Duration = QuestionSelectionDuration, // Duration in seconds for client timer
            Phase = "SelectingQuestion",
            PlayerContinues = false
        });

        // Client will handle timeout and call NotifyPlayerTimeout when timer expires

        _logger.LogInformation($"Started first turn for player {currentPlayer.Name} (Creator: {currentPlayer.IsCreator}) in game {gameCode}");
        return true;
    }

    public async Task<bool> StartNewTurn(string gameCode)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null || gameRoom.Status != GameStatus.InProgress)
        {
            return false;
        }

        // Check if game should end (all questions used up)
        var gameEnded = await CheckAndHandleGameEnd(gameCode);
        if (gameEnded)
        {
            return false; // Game end event already sent
        }

        // Notify clients to cancel all timers
        await _hubContext.Clients.Group(gameCode).SendAsync("AllTimersCancelled");

        // Advance to next player
        await _gameService.AdvanceTurnAsync(gameCode);
        var updatedGameRoom = _storage.GetGameRoom(gameCode);
        var currentPlayer = await _gameService.GetCurrentPlayerAsync(gameCode);

        if (currentPlayer == null)
        {
            return false;
        }

        // Transition to question selection phase using database state ID
        var selectingQuestionStateId = _gameStateMapping.GetSelectingQuestionStateId();
        updatedGameRoom!.GameState.CurrentGameStateId = selectingQuestionStateId;
        updatedGameRoom.GameState.CurrentPhase = TurnPhase.SelectingQuestion; // Keep for backward compatibility
        updatedGameRoom.GameState.CurrentQuestionId = null;
        updatedGameRoom.GameState.PlayersAnswered.Clear();
        updatedGameRoom.GameState.PlayerAnswers.Clear();
        updatedGameRoom.GameState.TurnStartTime = DateTime.UtcNow; // Track when question selection started
        _storage.UpdateGameRoom(updatedGameRoom);
        
        // Update database state
        _ = Task.Run(async () => await UpdateGameStateInDatabaseAsync(gameCode, selectingQuestionStateId));

        // Notify all players about the new turn with duration (client handles countdown and timeout)
        await _hubContext.Clients.Group(gameCode).SendAsync("TurnStarted", new
        {
            CurrentPlayerId = currentPlayer.Id,
            CurrentPlayerName = currentPlayer.Name,
            TimeLimit = QuestionSelectionDuration,
            Duration = QuestionSelectionDuration, // Duration in seconds for client timer
            Phase = "SelectingQuestion",
            PlayerContinues = false
        });

        // Client will handle timeout and call NotifyPlayerTimeout when timer expires

        _logger.LogInformation($"Started new turn for player {currentPlayer.Name} in game {gameCode}");
        return true;
    }

    public async Task<bool> ContinuePlayerTurn(string gameCode, string playerId)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null || gameRoom.Status != GameStatus.InProgress)
        {
            return false;
        }

        var player = gameRoom.Players.FirstOrDefault(p => p.Id == playerId);
        if (player == null)
        {
            return false;
        }

        // Check if game should end (all questions used up)
        var gameEnded = await CheckAndHandleGameEnd(gameCode);
        if (gameEnded)
        {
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

        // Notify all players that the same player continues with duration (client handles countdown and timeout)
        await _hubContext.Clients.Group(gameCode).SendAsync("TurnStarted", new
        {
            CurrentPlayerId = playerId,
            CurrentPlayerName = player.Name,
            TimeLimit = QuestionSelectionDuration,
            Duration = QuestionSelectionDuration, // Duration in seconds for client timer
            Phase = "SelectingQuestion",
            PlayerContinues = true,
            ContinuingPlayerName = player.Name
        });

        // Client will handle timeout and call NotifyPlayerTimeout when timer expires

        _logger.LogInformation($"Player {player.Name} continues their turn in game {gameCode}");
        return true;
    }

    public async Task<bool> StartAnsweringPhase(string gameCode, int questionId)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        var selectingQuestionStateId = _gameStateMapping.GetSelectingQuestionStateId();
        if (gameRoom == null || gameRoom.GameState.CurrentGameStateId != selectingQuestionStateId)
        {
            return false;
        }

        var question = await _questionService.GetQuestionByIdAsync(questionId);
        if (question == null)
        {
            return false;
        }

        // Notify clients to cancel question selection timer
        await _hubContext.Clients.Group(gameCode).SendAsync("TimerCancelled", new
        {
            Type = "QuestionSelection",
            PlayerId = gameRoom.GameState.CurrentPlayerId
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
            Duration = AnswerPhaseDuration, // Duration in seconds for first player to answer
            CurrentPlayerId = gameRoom.GameState.CurrentPlayerId
        });

        // Client will handle timeout and call NotifyPlayerTimeout when timer expires

        _logger.LogInformation($"Started answering phase for question {questionId} in game {gameCode}");
        return true;
    }

    public async Task<bool> ProcessAnswer(string gameCode, string playerId, int answerIndex)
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

        // Notify clients to cancel answer timer
        await _hubContext.Clients.Group(gameCode).SendAsync("TimerCancelled", new
        {
            Type = "Answer",
            PlayerId = playerId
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

        // Award points if correct
        if (isCorrect)
        {
            var oldScore = player.Score;
            await _playerService.UpdatePlayerScoreAsync(playerId, question.Points);
            _logger.LogInformation($"Player {player.Name} answered correctly and earned {question.Points} points. Score: {oldScore} -> {player.Score}");
        }

        _storage.UpdateGameRoom(gameRoom);
        
        // Trigger sync for player answer
        if (_syncService != null)
        {
            _ = Task.Run(async () => await _syncService.HandleDataChangeAsync(gameCode, "player_answered"));
        }

        // Compute next player to answer (if any)
        var nextPlayer = GetNextAvailablePlayerToAnswer(gameRoom, playerId);

        // Notify all players about the answer
        await _hubContext.Clients.Group(gameCode).SendAsync("PlayerAnswered", new
        {
            PlayerId = playerId,
            PlayerName = player.Name,
            IsCorrect = isCorrect,
            Message = isCorrect 
                ? $"{player.Name} answered correctly! ✓ (+{question.Points} points)"
                : $"{player.Name} answered incorrectly ✗",
            NextPlayerId = nextPlayer?.Id,
            NextPlayerName = nextPlayer?.Name
        });

        // Update state to "Evaluating Answer" (ID 12)
        var evaluatingAnswerStateId = _gameStateMapping.GetEvaluatingAnswerStateId();
        gameRoom.GameState.CurrentGameStateId = evaluatingAnswerStateId;
        _storage.UpdateGameRoom(gameRoom);
        
        // Update database state
        _ = Task.Run(async () => await UpdateGameStateInDatabaseAsync(gameCode, evaluatingAnswerStateId));

        // If correct answer, immediately show the correct answer to all players
        if (isCorrect)
        {
            await _hubContext.Clients.Group(gameCode).SendAsync("CorrectAnswerRevealed", new
            {
                Question = question.Question,
                CorrectAnswerIndex = question.CorrectAnswerIndex,
                CorrectAnswer = question.Answers[question.CorrectAnswerIndex].Text,
                CorrectPlayerName = player.Name,
                Points = question.Points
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
            // Player answered correctly - they continue
            await EndQuestion(gameCode, true, playerId);
        }
        else
        {
            // Move to next player or end question
            await MoveToNextPlayerOrEndQuestion(gameCode);
        }

        return true;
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
        await _hubContext.Clients.Group(gameCode).SendAsync("PlayerAnswered", new
        {
            PlayerId = playerId,
            PlayerName = player.Name,
            IsCorrect = false,
            Message = $"{player.Name} timed out ⏰ (treated as incorrect)",
            NextPlayerId = nextPlayer?.Id,
            NextPlayerName = nextPlayer?.Name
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
        if (gameRoom.GameState.CurrentPlayerId != playerId)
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
        await _hubContext.Clients.Group(gameCode).SendAsync("PlayerTimedOut", new
        {
            PlayerId = playerId,
            Type = "QuestionSelection",
            Message = $"Player timed out during question selection"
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
        var orderedPlayers = gameRoom.Players
            .Where(p => p.Status != PlayerStatus.Disconnected)
            .OrderBy(p => p.JoinOrder)
            .ToList();

        if (orderedPlayers.Count == 0)
        {
            return null;
        }

        int startIndex = orderedPlayers.FindIndex(p => p.Id == currentPlayerId);
        if (startIndex < 0)
        {
            startIndex = -1;
        }

        for (int step = 1; step <= orderedPlayers.Count; step++)
        {
            int idx = (startIndex + step) % orderedPlayers.Count;
            var candidate = orderedPlayers[idx];
            if (!gameRoom.GameState.PlayersAnswered.Contains(candidate.Id))
            {
                return candidate;
            }
        }

        return null;
    }

    public async Task<bool> EndQuestion(string gameCode, bool playerContinues = false, string continuingPlayerId = "")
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

        // Notify clients to cancel all timers
        await _hubContext.Clients.Group(gameCode).SendAsync("AllTimersCancelled");

        // Show results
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
            NoOneAnsweredCorrectly = !gameRoom.GameState.PlayerAnswers.Values.Any(answer => answer == question.CorrectAnswerIndex),
            PlayerContinues = playerContinues,
            ContinuingPlayerName = playerContinues ? gameRoom.Players.FirstOrDefault(p => p.Id == continuingPlayerId)?.Name : ""
        };

        await _hubContext.Clients.Group(gameCode).SendAsync("QuestionEnded", results);

        // Also send GameRoomUpdated to ensure all components get the updated scores
        var currentPlayer = await _gameService.GetCurrentPlayerAsync(gameCode);
        var categoriesWithQuestions = await GetCategoriesWithQuestionsAsync(gameRoom.SelectedCategories, gameCode);
        var gameRoomDto = await MapToGameRoomDtoAsync(gameRoom);
        
        await _hubContext.Clients.Group(gameCode).SendAsync("GameRoomUpdated", new
        {
            GameRoom = gameRoomDto,
            CurrentPlayer = currentPlayer,
            CategoriesWithQuestions = categoriesWithQuestions
        });

        // Wait for results to be displayed
        await Task.Delay(QuestionEndDelay * 1000);

        if (playerContinues && !string.IsNullOrEmpty(continuingPlayerId))
        {
            // Same player continues
            await ContinuePlayerTurn(gameCode, continuingPlayerId);
        }
        else
        {
            // Start new turn with next player
            await StartNewTurn(gameCode);
        }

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

        // Handle based on current game phase before removing player
        var selectingQuestionStateId = _gameStateMapping.GetSelectingQuestionStateId();
        var answeringQuestionStateId = _gameStateMapping.GetAnsweringQuestionStateId();
        
        if (gameRoom.GameState.CurrentGameStateId == selectingQuestionStateId && 
            gameRoom.GameState.CurrentPlayerId == playerId)
        {
            // Player was selecting a question, move to next player
            await StartNewTurn(gameCode);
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

        // Remove player from the game room entirely
        gameRoom.Players.Remove(player);
        _storage.RemovePlayer(playerId);

        // Trigger sync for player leaving
        if (_syncService != null)
        {
            _ = Task.Run(async () => await _syncService.HandleDataChangeAsync(gameCode, "player_left"));
        }

        // IMPORTANT: Send PlayerDisconnected event BEFORE checking if game should be removed
        // This ensures all clients are notified even if the game is removed
        await _hubContext.Clients.Group(gameCode).SendAsync("PlayerDisconnected", player);
        _logger.LogInformation($"Sent PlayerDisconnected event for player {player.Name} in game {gameCode}");

        // Check if this was the creator disconnecting
        bool wasCreator = gameRoom.CreatorId == playerId;
        
        // If creator left, assign new creator if there are other players
        if (wasCreator && gameRoom.Players.Count > 0)
        {
            var newCreator = gameRoom.Players.First();
            newCreator.IsCreator = true;
            gameRoom.CreatorId = newCreator.Id;
        }

        // If no players left, handle based on room type
        if (gameRoom.Players.Count == 0)
        {
            if (gameRoom.IsStaticRoom)
            {
                // Static room - keep it alive, just update last activity
                gameRoom.LastActivity = DateTime.UtcNow;
                gameRoom.GracePeriodEndTime = null; // Clear any grace period
                _storage.UpdateGameRoom(gameRoom);
                _logger.LogInformation($"Static game {gameCode} has no players but remains available for joining");
                // Note: PlayerDisconnected event already sent above
                return;
            }
            else if (wasCreator && gameRoom.Status == GameStatus.Waiting)
            {
                // Creator disconnected from waiting room - start 5-second grace period
                gameRoom.GracePeriodEndTime = DateTime.UtcNow.AddSeconds(5);
                _storage.UpdateGameRoom(gameRoom);
                
                _logger.LogInformation($"Creator disconnected from waiting game {gameCode}. Starting 5-second grace period.");
                
                // Schedule game removal after grace period
                _ = Task.Delay(5000).ContinueWith(async _ =>
                {
                    await RemoveGameAfterGracePeriod(gameCode);
                });
                
                // Note: PlayerDisconnected event already sent above
                return;
            }
            else
            {
                // Non-creator or game in progress - remove immediately
                _storage.RemoveGameRoom(gameCode);
                _logger.LogInformation($"Game {gameCode} removed - no players remaining");
                // Note: PlayerDisconnected event already sent above
                return;
            }
        }

        _storage.UpdateGameRoom(gameRoom);

        // Send updated game room to all remaining players
        var currentPlayer = await _gameService.GetCurrentPlayerAsync(gameCode);
        var categoriesWithQuestions = await GetCategoriesWithQuestionsAsync(gameRoom.SelectedCategories, gameCode);
        var gameRoomDto = await MapToGameRoomDtoAsync(gameRoom);
        
        await _hubContext.Clients.Group(gameCode).SendAsync("GameRoomUpdated", new
        {
            GameRoom = gameRoomDto,
            CurrentPlayer = currentPlayer,
            CategoriesWithQuestions = categoriesWithQuestions
        });
        
        _logger.LogInformation($"Player {player.Name} removed from game {gameCode}. Players remaining: {gameRoom.Players.Count}");
    }

    private async Task MoveToNextPlayerOrEndQuestion(string gameCode)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null)
        {
            return;
        }

        var activePlayers = gameRoom.Players.Where(p => p.Status != PlayerStatus.Disconnected).ToList();
        var answeredCount = gameRoom.GameState.PlayersAnswered.Count;

        if (answeredCount >= activePlayers.Count)
        {
            // All players have answered, end the question
            await EndQuestion(gameCode, false);
        }
        else
        {
            // Move to next player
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
                await _hubContext.Clients.Group(gameCode).SendAsync("NextPlayerTurn", new
                {
                    PlayerId = nextPlayer.Id,
                    PlayerName = nextPlayer.Name,
                    TimeLimit = AnswerPhaseDuration,
                    Duration = AnswerPhaseDuration // Duration in seconds for client timer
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
                // No more players available, end question
                await EndQuestion(gameCode, false);
            }
        }
    }

    private Models.Game.Player? GetNextPlayerToAnswer(Models.Game.GameRoom gameRoom)
    {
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
            return null;
        }

        _logger.LogInformation($"GetNextPlayerToAnswer: Last answered player index: {lastAnsweredIndex}, Total active players: {activePlayers.Count}, Players answered: {gameRoom.GameState.PlayersAnswered.Count}");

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

        _logger.LogWarning($"GetNextPlayerToAnswer: No available next player found in game {gameRoom.Code}. All players have answered.");
        return null; // All players have answered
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
        await _hubContext.Clients.Group(gameCode).SendAsync("GameEnded", gameEndResults);

        // Also send updated game room status
        var currentPlayer = await _gameService.GetCurrentPlayerAsync(gameCode);
        var categoriesWithQuestions = await GetCategoriesWithQuestionsAsync(gameRoom.SelectedCategories, gameCode);
        var gameRoomDto = await MapToGameRoomDtoAsync(gameRoom);
        
        await _hubContext.Clients.Group(gameCode).SendAsync("GameRoomUpdated", new
        {
            GameRoom = gameRoomDto,
            CurrentPlayer = currentPlayer,
            CategoriesWithQuestions = categoriesWithQuestions
        });

        _logger.LogInformation($"Game {gameCode} ended. Winner(s): {string.Join(", ", winners.Select(w => w.PlayerName))}");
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
        await _hubContext.Clients.Group(gameCode).SendAsync("PhaseChanged", new
        {
            OldPhase = oldPhase.ToString(),
            NewPhase = newPhase.ToString(),
            GameCode = gameCode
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
