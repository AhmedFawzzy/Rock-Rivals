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
    private readonly ITimerService _timerService;
    private readonly IHubContext<GameHub> _hubContext;
    private readonly ILogger<GameStateService> _logger;
    private readonly ICacheToDatabaseSyncService? _syncService;

    public GameStateService(InMemoryStorage storage, IGameService gameService, 
                           IPlayerService playerService, IQuestionService questionService,
                           ITimerService timerService, IHubContext<GameHub> hubContext, 
                           ILogger<GameStateService> logger, ICacheToDatabaseSyncService? syncService = null)
    {
        _storage = storage;
        _gameService = gameService;
        _playerService = playerService;
        _questionService = questionService;
        _timerService = timerService;
        _hubContext = hubContext;
        _logger = logger;
        _syncService = syncService;
    }

    public async Task<bool> TransitionToPhase(string gameCode, TurnPhase newPhase)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null || !CanTransitionTo(gameRoom, newPhase))
        {
            return false;
        }

        var oldPhase = gameRoom.GameState.CurrentPhase;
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

        // Cancel any existing timers
        await _timerService.CancelAllTimers(gameCode);

        // Get the current player (should be the creator)
        var currentPlayer = await _gameService.GetCurrentPlayerAsync(gameCode);
        if (currentPlayer == null)
        {
            return false;
        }

        // Transition to question selection phase
        gameRoom.GameState.CurrentPhase = TurnPhase.SelectingQuestion;
        gameRoom.GameState.CurrentQuestionId = null;
        gameRoom.GameState.PlayersAnswered.Clear();
        gameRoom.GameState.PlayerAnswers.Clear();
        _storage.UpdateGameRoom(gameRoom);

        // Notify all players about the first turn
        await _hubContext.Clients.Group(gameCode).SendAsync("TurnStarted", new
        {
            CurrentPlayerId = currentPlayer.Id,
            TimeLimit = 60,
            Phase = "SelectingQuestion",
            PlayerContinues = false
        });

        // Start question selection timer
        await _timerService.StartQuestionSelectionTimer(gameCode, currentPlayer.Id, 60);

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

        // Cancel any existing timers
        await _timerService.CancelAllTimers(gameCode);

        // Advance to next player
        await _gameService.AdvanceTurnAsync(gameCode);
        var updatedGameRoom = _storage.GetGameRoom(gameCode);
        var currentPlayer = await _gameService.GetCurrentPlayerAsync(gameCode);

        if (currentPlayer == null)
        {
            return false;
        }

        // Transition to question selection phase
        updatedGameRoom!.GameState.CurrentPhase = TurnPhase.SelectingQuestion;
        updatedGameRoom.GameState.CurrentQuestionId = null;
        updatedGameRoom.GameState.PlayersAnswered.Clear();
        updatedGameRoom.GameState.PlayerAnswers.Clear();
        _storage.UpdateGameRoom(updatedGameRoom);

        // Notify all players about the new turn
        await _hubContext.Clients.Group(gameCode).SendAsync("TurnStarted", new
        {
            CurrentPlayerId = currentPlayer.Id,
            TimeLimit = 60,
            Phase = "SelectingQuestion",
            PlayerContinues = false
        });

        // Start question selection timer
        await _timerService.StartQuestionSelectionTimer(gameCode, currentPlayer.Id, 60);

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

        // Cancel any existing timers
        await _timerService.CancelAllTimers(gameCode);

        // Reset game state for new question
        gameRoom.GameState.CurrentPhase = TurnPhase.SelectingQuestion;
        gameRoom.GameState.CurrentQuestionId = null;
        gameRoom.GameState.PlayersAnswered.Clear();
        gameRoom.GameState.PlayerAnswers.Clear();
        gameRoom.GameState.CurrentPlayerId = playerId; // Keep same player
        _storage.UpdateGameRoom(gameRoom);

        // Notify all players that the same player continues
        await _hubContext.Clients.Group(gameCode).SendAsync("TurnStarted", new
        {
            CurrentPlayerId = playerId,
            TimeLimit = 60,
            Phase = "SelectingQuestion",
            PlayerContinues = true,
            ContinuingPlayerName = player.Name
        });

        // Start question selection timer
        await _timerService.StartQuestionSelectionTimer(gameCode, playerId, 60);

        _logger.LogInformation($"Player {player.Name} continues their turn in game {gameCode}");
        return true;
    }

    public async Task<bool> StartAnsweringPhase(string gameCode, int questionId)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null || gameRoom.GameState.CurrentPhase != TurnPhase.SelectingQuestion)
        {
            return false;
        }

        var question = await _questionService.GetQuestionByIdAsync(questionId);
        if (question == null)
        {
            return false;
        }

        // Cancel question selection timer
        await _timerService.CancelTimer(gameCode, gameRoom.GameState.CurrentPlayerId, TimerType.QuestionSelection);

        // Mark question as used
        _questionService.MarkQuestionAsUsed(questionId, gameCode);
        
        // Trigger sync for question usage
        if (_syncService != null)
        {
            _ = Task.Run(async () => await _syncService.HandleDataChangeAsync(gameCode, "question_used"));
        }

        // Update game state
        gameRoom.GameState.CurrentPhase = TurnPhase.AnsweringQuestion;
        gameRoom.GameState.CurrentQuestionId = questionId;
        gameRoom.GameState.QuestionStartTime = DateTime.UtcNow;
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

        await _hubContext.Clients.Group(gameCode).SendAsync("QuestionSelected", questionForClients);

        // Start answer timer for the question selector (first to answer)
        await _timerService.StartAnswerTimer(gameCode, gameRoom.GameState.CurrentPlayerId, 15);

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

        // Cancel the current player's timer
        await _timerService.CancelTimer(gameCode, playerId, TimerType.Answer);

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

        // Wait a moment for UI feedback
        await Task.Delay(2000);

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
        await Task.Delay(2000);

        // Move to next player or end question (same logic as incorrect answers)
        await MoveToNextPlayerOrEndQuestion(gameCode);

        return true;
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

        // Cancel all active timers
        await _timerService.CancelAllTimers(gameCode);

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
        await Task.Delay(4000);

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

        // Cancel any timers for this player
        await _timerService.CancelTimer(gameCode, playerId, TimerType.QuestionSelection);
        await _timerService.CancelTimer(gameCode, playerId, TimerType.Answer);

        // Handle based on current game phase before removing player
        if (gameRoom.GameState.CurrentPhase == TurnPhase.SelectingQuestion && 
            gameRoom.GameState.CurrentPlayerId == playerId)
        {
            // Player was selecting a question, move to next player
            await StartNewTurn(gameCode);
        }
        else if (gameRoom.GameState.CurrentPhase == TurnPhase.AnsweringQuestion)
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
                
                return;
            }
            else
            {
                // Non-creator or game in progress - remove immediately
                _storage.RemoveGameRoom(gameCode);
                _logger.LogInformation($"Game {gameCode} removed - no players remaining");
                return;
            }
        }

        _storage.UpdateGameRoom(gameRoom);

        // Notify other players
        await _hubContext.Clients.Group(gameCode).SendAsync("PlayerDisconnected", playerId);
        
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
                // Notify that it's the next player's turn
                await _hubContext.Clients.Group(gameCode).SendAsync("NextPlayerTurn", new
                {
                    PlayerId = nextPlayer.Id,
                    PlayerName = nextPlayer.Name,
                    TimeLimit = 15
                });

                // Give the next player 5 seconds to read the question before starting the timer
                await Task.Delay(5000);

                await _timerService.StartAnswerTimer(gameCode, nextPlayer.Id, 15);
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

        var lastAnsweredPlayer = gameRoom.GameState.PlayersAnswered.LastOrDefault();
        if (lastAnsweredPlayer == null)
        {
            return null;
        }

        var lastAnsweredIndex = activePlayers.FindIndex(p => p.Id == lastAnsweredPlayer);
        if (lastAnsweredIndex == -1)
        {
            return null;
        }

        // Find next player who hasn't answered yet
        for (int i = 1; i <= activePlayers.Count; i++)
        {
            var nextIndex = (lastAnsweredIndex + i) % activePlayers.Count;
            var nextPlayer = activePlayers[nextIndex];
            
            if (!gameRoom.GameState.PlayersAnswered.Contains(nextPlayer.Id))
            {
                return nextPlayer;
            }
        }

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

        // Cancel all active timers
        await _timerService.CancelAllTimers(gameCode);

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
        var currentPhase = gameRoom.GameState.CurrentPhase;

        // Define valid transitions
        return (currentPhase, newPhase) switch
        {
            (TurnPhase.SelectingQuestion, TurnPhase.AnsweringQuestion) => true,
            (TurnPhase.AnsweringQuestion, TurnPhase.SelectingQuestion) => true,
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
            CurrentPhase = gameRoom.GameState.CurrentPhase,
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
}
