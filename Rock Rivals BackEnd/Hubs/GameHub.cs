using Microsoft.AspNetCore.SignalR;
using Rock_Rivals_BackEnd.Enums;
using Rock_Rivals_BackEnd.Services.Interfaces;
using Rock_Rivals_BackEnd.Data;

namespace Rock_Rivals_BackEnd.Hubs;

public class GameHub : Hub
{
    private readonly IGameService _gameService;
    private readonly IPlayerService _playerService;
    private readonly IQuestionService _questionService;
    private readonly InMemoryStorage _storage;
    private readonly ILogger<GameHub> _logger;

    public GameHub(IGameService gameService, IPlayerService playerService, 
                   IQuestionService questionService, InMemoryStorage storage, ILogger<GameHub> logger)
    {
        _gameService = gameService;
        _playerService = playerService;
        _questionService = questionService;
        _storage = storage;
        _logger = logger;
    }

    public override async Task OnConnectedAsync()
    {
        _logger.LogInformation($"Client connected: {Context.ConnectionId}");
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        _logger.LogInformation($"Client disconnected: {Context.ConnectionId}, Exception: {exception?.Message}");
        var player = _storage.GetPlayerByConnectionId(Context.ConnectionId);
        if (player != null)
        {
            await _playerService.UpdatePlayerStatusAsync(player.Id, PlayerStatus.Disconnected);
            await Clients.Group(player.GameRoomId).SendAsync("PlayerDisconnected", player.Id);
            
            // Check if the disconnected player was in the middle of answering a question
            await HandlePlayerDisconnectionDuringAnswering(player.GameRoomId, player.Id);
        }
        await base.OnDisconnectedAsync(exception);
    }

    // Connection Management
    public async Task JoinGameGroup(string gameCode, string playerId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, gameCode);
        await _playerService.SetPlayerConnectionAsync(playerId, Context.ConnectionId);
        
        var gameRoom = await _gameService.GetGameStatusAsync(gameCode);
        if (gameRoom != null)
        {
            var player = gameRoom.Players.FirstOrDefault(p => p.Id == playerId);
            if (player != null)
            {
                await Clients.Group(gameCode).SendAsync("PlayerReconnected", player);
            }
        }
    }

    public async Task LeaveGameGroup(string gameCode)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, gameCode);
    }

    // Game Flow Methods
    public async Task CreateGame(string creatorName, string gameName = "")
    {
        try
        {
            var gameRoom = await _gameService.CreateGameAsync(creatorName, gameName);
            var creator = gameRoom.Players.First();
            
            await _playerService.SetPlayerConnectionAsync(creator.Id, Context.ConnectionId);
            await Groups.AddToGroupAsync(Context.ConnectionId, gameRoom.Code);
            
            await Clients.Caller.SendAsync("GameCreated", new
            {
                GameCode = gameRoom.Code,
                Player = creator,
                GameRoom = gameRoom
            });
        }
        catch (Exception ex)
        {
            await Clients.Caller.SendAsync("Error", "Failed to create game: " + ex.Message);
        }
    }

    public async Task CreateGameWithCategories(string creatorName, int[] categoryIds, string gameName = "")
    {
        try
        {
            var gameRoom = await _gameService.CreateGameWithCategoriesAsync(creatorName, categoryIds, gameName);
            var creator = gameRoom.Players.First();
            
            await _playerService.SetPlayerConnectionAsync(creator.Id, Context.ConnectionId);
            await Groups.AddToGroupAsync(Context.ConnectionId, gameRoom.Code);
            
            await Clients.Caller.SendAsync("GameCreated", new
            {
                GameCode = gameRoom.Code,
                Player = creator,
                GameRoom = gameRoom
            });
        }
        catch (Exception ex)
        {
            await Clients.Caller.SendAsync("Error", "Failed to create game: " + ex.Message);
        }
    }

    public async Task JoinGame(string gameCode, string playerName)
    {
        try
        {
            var gameRoom = await _gameService.JoinGameAsync(gameCode, playerName);
            if (gameRoom == null)
            {
                await Clients.Caller.SendAsync("Error", "Could not join game. Game may be full or already started.");
                return;
            }

            var newPlayer = gameRoom.Players.Last();
            await _playerService.SetPlayerConnectionAsync(newPlayer.Id, Context.ConnectionId);
            await Groups.AddToGroupAsync(Context.ConnectionId, gameCode);

            // Notify all players about the new player
            await Clients.Group(gameCode).SendAsync("PlayerJoined", newPlayer);
            
            // Send current game state to the new player
            await Clients.Caller.SendAsync("GameJoined", new
            {
                Player = newPlayer,
                GameRoom = gameRoom
            });
        }
        catch (Exception ex)
        {
            await Clients.Caller.SendAsync("Error", "Failed to join game: " + ex.Message);
        }
    }

    public async Task SelectCategories(string gameCode, int[] categoryIds)
    {
        try
        {
            var success = await _gameService.SelectCategoriesAsync(gameCode, categoryIds);
            if (!success)
            {
                await Clients.Caller.SendAsync("Error", "Invalid category selection");
                return;
            }

            var categories = categoryIds.Select(id => _questionService.GetCategoryById(id))
                                      .Where(c => c != null)
                                      .ToList();

            await Clients.Group(gameCode).SendAsync("CategoriesSelected", categories);
        }
        catch (Exception ex)
        {
            await Clients.Caller.SendAsync("Error", "Failed to select categories: " + ex.Message);
        }
    }

    public async Task StartGame(string gameCode)
    {
        try
        {
            var success = await _gameService.StartGameAsync(gameCode);
            if (!success)
            {
                await Clients.Caller.SendAsync("Error", "Cannot start game. Check requirements.");
                return;
            }

            var gameRoom = await _gameService.GetGameStatusAsync(gameCode);
            if (gameRoom != null)
            {
                var currentPlayer = await _gameService.GetCurrentPlayerAsync(gameCode);
                
                await Clients.Group(gameCode).SendAsync("GameStarted", new
                {
                    GameRoom = gameRoom,
                    CurrentPlayer = currentPlayer
                });

                await Clients.Group(gameCode).SendAsync("TurnStarted", new
                {
                    CurrentPlayerId = currentPlayer?.Id,
                    TimeLimit = 60, // 60 seconds for question selection
                    Phase = "SelectingQuestion"
                });
            }
        }
        catch (Exception ex)
        {
            await Clients.Caller.SendAsync("Error", "Failed to start game: " + ex.Message);
        }
    }

    public async Task SelectQuestion(string gameCode, int questionId)
    {
        try
        {
            var gameRoom = await _gameService.GetGameStatusAsync(gameCode);
            if (gameRoom == null) return;

            var player = _storage.GetPlayerByConnectionId(Context.ConnectionId);
            if (player == null) return;

            // Validate it's the player's turn
            var isPlayerTurn = await _gameService.IsPlayerTurnAsync(gameCode, player.Id);
            if (!isPlayerTurn)
            {
                await Clients.Caller.SendAsync("Error", "It's not your turn");
                return;
            }

            // Check if question is already used
            if (_questionService.IsQuestionUsed(questionId, gameCode))
            {
                await Clients.Caller.SendAsync("Error", "Question already used");
                return;
            }

            var question = _questionService.GetQuestionById(questionId);
            if (question == null)
            {
                await Clients.Caller.SendAsync("Error", "Invalid question");
                return;
            }

            // Mark question as used and update game state
            _questionService.MarkQuestionAsUsed(questionId, gameCode);
            gameRoom.GameState.CurrentQuestionId = questionId;
            gameRoom.GameState.CurrentPhase = TurnPhase.AnsweringQuestion;
            gameRoom.GameState.QuestionStartTime = DateTime.UtcNow;
            gameRoom.GameState.PlayersAnswered.Clear();
            gameRoom.GameState.PlayerAnswers.Clear();

            _storage.UpdateGameRoom(gameRoom);

            // Start a timer to auto-end the question if no answer is given
            _ = Task.Delay(15000).ContinueWith(async _ =>
            {
                var currentGameRoom = await _gameService.GetGameStatusAsync(gameCode);
                if (currentGameRoom?.GameState.CurrentQuestionId == questionId && 
                    currentGameRoom.GameState.PlayersAnswered.Count == 0)
                {
                    var currentQuestion = _questionService.GetQuestionById(questionId);
                    if (currentQuestion != null)
                    {
                        await EndQuestion(gameCode, currentGameRoom, currentQuestion);
                    }
                }
            });

            // Send question to all players (without correct answer info)
            var questionForClients = new
            {
                Id = question.Id,
                Question = question.Question,
                Answers = question.Answers.Select((a, index) => new { Index = index, Text = a.Text }).ToList(),
                CurrentPlayerId = player.Id
            };

            await Clients.Group(gameCode).SendAsync("QuestionSelected", questionForClients);

            // Start answer timer (15 seconds for single player answer)
            await Clients.Group(gameCode).SendAsync("AnswerTimerStarted", new
            {
                TimeLimit = 15,
                QuestionId = questionId
            });
        }
        catch (Exception ex)
        {
            await Clients.Caller.SendAsync("Error", "Failed to select question: " + ex.Message);
        }
    }

    public async Task SubmitAnswer(string gameCode, int answerIndex)
    {
        try
        {
            var gameRoom = await _gameService.GetGameStatusAsync(gameCode);
            if (gameRoom == null) return;

            var player = _storage.GetPlayerByConnectionId(Context.ConnectionId);
            if (player == null) return;

            if (gameRoom.GameState.CurrentQuestionId == null) return;

            // Check if player already answered
            if (gameRoom.GameState.PlayersAnswered.Contains(player.Id))
            {
                await Clients.Caller.SendAsync("Error", "You already answered this question");
                return;
            }

            // Determine who can answer based on the current state
            var canAnswer = false;
            if (gameRoom.GameState.PlayersAnswered.Count == 0)
            {
                // First answer: only the question selector can answer
                var currentPlayer = await _gameService.GetCurrentPlayerAsync(gameCode);
                canAnswer = currentPlayer != null && player.Id == currentPlayer.Id;
            }
            else
            {
                // Subsequent answers: next player in order can answer
                var activePlayers = gameRoom.Players.Where(p => p.Status != PlayerStatus.Disconnected).OrderBy(p => p.JoinOrder).ToList();
                var lastAnsweredPlayer = gameRoom.GameState.PlayersAnswered.Last();
                var lastAnsweredIndex = activePlayers.FindIndex(p => p.Id == lastAnsweredPlayer);
                var nextPlayerIndex = (lastAnsweredIndex + 1) % activePlayers.Count;
                var nextPlayer = activePlayers[nextPlayerIndex];
                
                canAnswer = player.Id == nextPlayer.Id;
            }

            if (!canAnswer)
            {
                await Clients.Caller.SendAsync("Error", "It's not your turn to answer");
                return;
            }

            var question = _questionService.GetQuestionById(gameRoom.GameState.CurrentQuestionId.Value);
            if (question == null) return;

            var isCorrect = answerIndex == question.CorrectAnswerIndex;
            
            // Record answer
            gameRoom.GameState.PlayersAnswered.Add(player.Id);
            gameRoom.GameState.PlayerAnswers[player.Id] = answerIndex;

            // Award points if correct
            if (isCorrect)
            {
                int pointsEarned = question.Points;
                await _playerService.UpdatePlayerScoreAsync(player.Id, pointsEarned);
                _logger.LogInformation($"Player {player.Name} answered correctly and earned {pointsEarned} points");
                
                // Send correct answer message
                await Clients.Group(gameCode).SendAsync("PlayerAnswered", new
                {
                    PlayerId = player.Id,
                    PlayerName = player.Name,
                    IsCorrect = true,
                    Message = $"{player.Name} answered correctly! ✓ (+{question.Points} points)"
                });
                
                // Wait 3 seconds before continuing the streak
                await Task.Delay(3000);
                
                // Player answered correctly - they get to continue with another question
                await ContinuePlayerStreak(gameCode, gameRoom, player);
                return;
            }
            else
            {
                _logger.LogInformation($"Player {player.Name} answered incorrectly");
            }

            _storage.UpdateGameRoom(gameRoom);

            // Send incorrect answer message
            await Clients.Group(gameCode).SendAsync("PlayerAnswered", new
            {
                PlayerId = player.Id,
                PlayerName = player.Name,
                IsCorrect = false,
                Message = $"{player.Name} answered incorrectly ✗"
            });
            
            // Wait 3 seconds before proceeding
            await Task.Delay(3000);

            // Check if all players have answered (if no one got it correct)
            var totalActivePlayers = gameRoom.Players.Where(p => p.Status != PlayerStatus.Disconnected).Count();
            if (gameRoom.GameState.PlayersAnswered.Count >= totalActivePlayers)
            {
                // All players answered incorrectly, end the question and move to next turn
                _logger.LogInformation($"All {totalActivePlayers} players answered incorrectly. Ending question and moving to next turn.");
                await EndQuestion(gameCode, gameRoom, question);
            }
            else
            {
                // More players can still answer, continue the round
                var nextPlayer = GetNextPlayerToAnswer(gameRoom);
                if (nextPlayer != null)
                {
                    await Clients.Group(gameCode).SendAsync("NextPlayerTurn", new
                    {
                        PlayerId = nextPlayer.Id,
                        PlayerName = nextPlayer.Name,
                        TimeLimit = 10 // 10 seconds for subsequent answers
                    });
                }
            }
        }
        catch (Exception ex)
        {
            await Clients.Caller.SendAsync("Error", "Failed to submit answer: " + ex.Message);
        }
    }

    private async Task ContinuePlayerStreak(string gameCode, Models.Game.GameRoom gameRoom, Models.Game.Player player)
    {
        // Show results for the correct answer
        var results = new
        {
            Question = gameRoom.GameState.CurrentQuestionId.HasValue ? 
                _questionService.GetQuestionById(gameRoom.GameState.CurrentQuestionId.Value)?.Question : "",
            CorrectAnswerIndex = gameRoom.GameState.CurrentQuestionId.HasValue ? 
                _questionService.GetQuestionById(gameRoom.GameState.CurrentQuestionId.Value)?.CorrectAnswerIndex : 0,
            CorrectAnswer = gameRoom.GameState.CurrentQuestionId.HasValue ? 
                _questionService.GetQuestionById(gameRoom.GameState.CurrentQuestionId.Value)?.Answers[
                    _questionService.GetQuestionById(gameRoom.GameState.CurrentQuestionId.Value)?.CorrectAnswerIndex ?? 0].Text : "",
            PlayerAnswers = gameRoom.GameState.PlayerAnswers.Select(pa => new
            {
                PlayerId = pa.Key,
                PlayerName = gameRoom.Players.FirstOrDefault(p => p.Id == pa.Key)?.Name,
                AnswerIndex = pa.Value,
                AnswerText = pa.Value >= 0 ? 
                    _questionService.GetQuestionById(gameRoom.GameState.CurrentQuestionId.Value)?.Answers[pa.Value].Text : "No answer",
                IsCorrect = pa.Value == (gameRoom.GameState.CurrentQuestionId.HasValue ? 
                    _questionService.GetQuestionById(gameRoom.GameState.CurrentQuestionId.Value)?.CorrectAnswerIndex : -1)
            }).ToList(),
            UpdatedScores = gameRoom.Players.Select(p => new
            {
                PlayerId = p.Id,
                PlayerName = p.Name,
                Score = p.Score
            }).ToList(),
            NoOneAnsweredCorrectly = false,
            PlayerContinues = true,
            ContinuingPlayerName = player.Name
        };

        await Clients.Group(gameCode).SendAsync("QuestionEnded", results);

        // Wait 3 seconds then start the next question for the same player
        await Task.Delay(3000);

        // Keep the same player for the next question
        gameRoom.GameState.CurrentPlayerId = player.Id;
        gameRoom.GameState.CurrentPhase = TurnPhase.SelectingQuestion;
        gameRoom.GameState.CurrentQuestionId = null;
        gameRoom.GameState.PlayersAnswered.Clear();
        gameRoom.GameState.PlayerAnswers.Clear();

        _storage.UpdateGameRoom(gameRoom);

        // Notify all players that the same player continues
        await Clients.Group(gameCode).SendAsync("TurnStarted", new
        {
            CurrentPlayerId = player.Id,
            TimeLimit = 60,
            Phase = "SelectingQuestion",
            PlayerContinues = true,
            ContinuingPlayerName = player.Name
        });
    }

    private async Task EndQuestion(string gameCode, Models.Game.GameRoom gameRoom, Models.Questions.QuestionCard question)
    {
        // Check if anyone answered correctly
        var correctAnswers = gameRoom.GameState.PlayerAnswers.Count(pa => pa.Value == question.CorrectAnswerIndex);
        var noOneAnsweredCorrectly = correctAnswers == 0;
        
        // Show results - only reveal incorrect answers at the end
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
            NoOneAnsweredCorrectly = noOneAnsweredCorrectly,
            PlayerContinues = false
        };

        await Clients.Group(gameCode).SendAsync("QuestionEnded", results);

        // Wait 3 seconds then advance turn to next player
        await Task.Delay(3000);

        await _gameService.AdvanceTurnAsync(gameCode);
        var updatedGameRoom = await _gameService.GetGameStatusAsync(gameCode);
        var currentPlayer = await _gameService.GetCurrentPlayerAsync(gameCode);

        _storage.UpdateGameRoom(updatedGameRoom);

        await Clients.Group(gameCode).SendAsync("TurnStarted", new
        {
            CurrentPlayerId = currentPlayer?.Id,
            TimeLimit = 60,
            Phase = "SelectingQuestion",
            PlayerContinues = false
        });
    }

    public async Task LeaveGame(string gameCode)
    {
        try
        {
            var player = _storage.GetPlayerByConnectionId(Context.ConnectionId);
            if (player == null) return;

            await _gameService.LeaveGameAsync(gameCode, player.Id);
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, gameCode);
            
            await Clients.Group(gameCode).SendAsync("PlayerLeft", player.Id);
            await Clients.Caller.SendAsync("GameLeft");
        }
        catch (Exception ex)
        {
            await Clients.Caller.SendAsync("Error", "Failed to leave game: " + ex.Message);
        }
    }

    public async Task NotifyPlayerTimeout(string gameCode)
    {
        try
        {
            var player = _storage.GetPlayerByConnectionId(Context.ConnectionId);
            if (player == null) return;

            var gameRoom = await _gameService.GetGameStatusAsync(gameCode);
            if (gameRoom == null || gameRoom.GameState.CurrentQuestionId == null) return;

            // Check if this player is the current answering player
            if (gameRoom.GameState.CurrentPlayerId == player.Id)
            {
                _logger.LogInformation($"Player {player.Name} notified timeout for themselves");
                await HandlePlayerTimeout(gameCode, player.Id);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error handling player timeout notification: {ex.Message}");
        }
    }





    private Models.Game.Player? GetNextPlayerInTurnOrder(Models.Game.GameRoom gameRoom)
    {
        var activePlayers = gameRoom.Players.Where(p => p.Status != PlayerStatus.Disconnected).OrderBy(p => p.JoinOrder).ToList();
        if (activePlayers.Count == 0) return null;

        // Get the current player (who selected the question)
        var currentPlayer = activePlayers.FirstOrDefault(p => p.Id == gameRoom.GameState.CurrentPlayerId);
        if (currentPlayer == null) return null;

        // Find the next player in turn order
        var currentIndex = activePlayers.FindIndex(p => p.Id == currentPlayer.Id);
        var nextIndex = (currentIndex + 1) % activePlayers.Count;
        
        return activePlayers[nextIndex];
    }

    private Models.Game.Player? GetNextPlayerToAnswer(Models.Game.GameRoom gameRoom)
    {
        var activePlayers = gameRoom.Players.Where(p => p.Status != PlayerStatus.Disconnected).OrderBy(p => p.JoinOrder).ToList();
        if (activePlayers.Count == 0) return null;

        var lastAnsweredPlayer = gameRoom.GameState.PlayersAnswered.Last();
        var lastAnsweredIndex = activePlayers.FindIndex(p => p.Id == lastAnsweredPlayer);
        var nextPlayerIndex = (lastAnsweredIndex + 1) % activePlayers.Count;
        
        return activePlayers[nextPlayerIndex];
    }

    private async Task HandlePlayerDisconnectionDuringAnswering(string gameCode, string disconnectedPlayerId)
    {
        try
        {
            var gameRoom = await _gameService.GetGameStatusAsync(gameCode);
            if (gameRoom == null || gameRoom.GameState.CurrentQuestionId == null) return;

            // Check if we're in the answering phase
            if (gameRoom.GameState.CurrentPhase != TurnPhase.AnsweringQuestion) return;

            // Check if the disconnected player was the current answering player
            if (gameRoom.GameState.CurrentPlayerId == disconnectedPlayerId)
            {
                _logger.LogInformation($"Current answering player {disconnectedPlayerId} disconnected during answering phase");
                
                // Find the next available player to answer
                var nextPlayer = GetNextAvailablePlayerToAnswer(gameRoom, disconnectedPlayerId);
                
                if (nextPlayer != null)
                {
                    // Update the current answering player
                    gameRoom.GameState.CurrentPlayerId = nextPlayer.Id;
                    _storage.UpdateGameRoom(gameRoom);

                    // Notify all clients about the turn reorganization
                    await Clients.Group(gameCode).SendAsync("TurnReorganized", new
                    {
                        PreviousPlayerId = disconnectedPlayerId,
                        PreviousPlayerName = gameRoom.Players.FirstOrDefault(p => p.Id == disconnectedPlayerId)?.Name ?? "Unknown Player",
                        NewPlayerId = nextPlayer.Id,
                        NewPlayerName = nextPlayer.Name,
                        Reason = "Player disconnected during answering",
                        TimeLimit = 15 // Give the new player 15 seconds to answer
                    });

                    // Start a new timer for the new player
                    _ = Task.Delay(15000).ContinueWith(async _ =>
                    {
                        var currentGameRoom = await _gameService.GetGameStatusAsync(gameCode);
                        if (currentGameRoom?.GameState.CurrentQuestionId == gameRoom.GameState.CurrentQuestionId && 
                            currentGameRoom.GameState.CurrentPlayerId == nextPlayer.Id &&
                            !currentGameRoom.GameState.PlayersAnswered.Contains(nextPlayer.Id))
                        {
                            // The new player didn't answer, move to the next player
                            await HandlePlayerTimeout(gameCode, nextPlayer.Id);
                        }
                    });
                }
                else
                {
                    // No more players available, end the question
                    var question = _questionService.GetQuestionById(gameRoom.GameState.CurrentQuestionId.Value);
                    if (question != null)
                    {
                        await EndQuestion(gameCode, gameRoom, question);
                    }
                }
            }
            else if (gameRoom.GameState.PlayersAnswered.Contains(disconnectedPlayerId))
            {
                // The disconnected player had already answered, just continue
                _logger.LogInformation($"Player {disconnectedPlayerId} disconnected but had already answered");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error handling player disconnection during answering: {ex.Message}");
        }
    }

    private async Task HandlePlayerTimeout(string gameCode, string timedOutPlayerId)
    {
        try
        {
            var gameRoom = await _gameService.GetGameStatusAsync(gameCode);
            if (gameRoom == null || gameRoom.GameState.CurrentQuestionId == null) return;

            // Check if this player has already been marked as timed out to prevent duplicates
            if (gameRoom.GameState.PlayersAnswered.Contains(timedOutPlayerId))
            {
                _logger.LogInformation($"Player {timedOutPlayerId} already marked as answered/timed out, skipping duplicate timeout");
                return;
            }

            // Mark the timed out player as having answered (with no answer)
            gameRoom.GameState.PlayersAnswered.Add(timedOutPlayerId);
            gameRoom.GameState.PlayerAnswers[timedOutPlayerId] = -1; // No answer selected

            _storage.UpdateGameRoom(gameRoom);

            // Find the next player to answer
            var nextPlayer = GetNextAvailablePlayerToAnswer(gameRoom, timedOutPlayerId);
            
            if (nextPlayer != null)
            {
                // Update the current answering player
                gameRoom.GameState.CurrentPlayerId = nextPlayer.Id;
                _storage.UpdateGameRoom(gameRoom);

                await Clients.Group(gameCode).SendAsync("NextPlayerTurn", new
                {
                    PlayerId = nextPlayer.Id,
                    PlayerName = nextPlayer.Name,
                    TimeLimit = 15,
                    Reason = "Previous player timed out"
                });

                // Start timer for the new player
                _ = Task.Delay(15000).ContinueWith(async _ =>
                {
                    var currentGameRoom = await _gameService.GetGameStatusAsync(gameCode);
                    if (currentGameRoom?.GameState.CurrentQuestionId == gameRoom.GameState.CurrentQuestionId && 
                        currentGameRoom.GameState.CurrentPlayerId == nextPlayer.Id &&
                        !currentGameRoom.GameState.PlayersAnswered.Contains(nextPlayer.Id))
                    {
                        await HandlePlayerTimeout(gameCode, nextPlayer.Id);
                    }
                });
            }
            else
            {
                // No more players available, end the question
                var question = _questionService.GetQuestionById(gameRoom.GameState.CurrentQuestionId.Value);
                if (question != null)
                {
                    await EndQuestion(gameCode, gameRoom, question);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error handling player timeout: {ex.Message}");
        }
    }

    private Models.Game.Player? GetNextAvailablePlayerToAnswer(Models.Game.GameRoom gameRoom, string currentPlayerId)
    {
        var activePlayers = gameRoom.Players.Where(p => p.Status != PlayerStatus.Disconnected).OrderBy(p => p.JoinOrder).ToList();
        if (activePlayers.Count == 0) return null;

        // Find the current player's index
        var currentIndex = activePlayers.FindIndex(p => p.Id == currentPlayerId);
        if (currentIndex == -1) return null;

        // Check all players starting from the next one
        for (int i = 1; i <= activePlayers.Count; i++)
        {
            var nextIndex = (currentIndex + i) % activePlayers.Count;
            var nextPlayer = activePlayers[nextIndex];
            
            // Check if this player hasn't answered yet
            if (!gameRoom.GameState.PlayersAnswered.Contains(nextPlayer.Id))
            {
                return nextPlayer;
            }
        }

        return null; // All players have answered
    }
} 