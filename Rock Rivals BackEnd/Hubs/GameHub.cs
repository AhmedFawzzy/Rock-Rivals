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
    public async Task CreateGame(string creatorName)
    {
        try
        {
            var gameRoom = await _gameService.CreateGameAsync(creatorName);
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

            // Send question to all players (without correct answer info)
            var questionForClients = new
            {
                Id = question.Id,
                Question = question.Question,
                Answers = question.Answers.Select((a, index) => new { Index = index, Text = a.Text }).ToList(),
                CurrentPlayerId = player.Id
            };

            await Clients.Group(gameCode).SendAsync("QuestionSelected", questionForClients);

            // Start answer timer (30 seconds)
            await Clients.Group(gameCode).SendAsync("AnswerTimerStarted", new
            {
                TimeLimit = 30,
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

            var question = _questionService.GetQuestionById(gameRoom.GameState.CurrentQuestionId.Value);
            if (question == null) return;

            var isCorrect = answerIndex == question.CorrectAnswerIndex;
            
            // Record answer
            gameRoom.GameState.PlayersAnswered.Add(player.Id);
            gameRoom.GameState.PlayerAnswers[player.Id] = answerIndex;

            // Award points if correct
            if (isCorrect)
            {
                await _playerService.UpdatePlayerScoreAsync(player.Id, 100);
                
                // End question immediately on correct answer
                await EndQuestion(gameCode, gameRoom, question);
                return;
            }

            _storage.UpdateGameRoom(gameRoom);

            // Notify that player answered (but don't reveal if correct/incorrect)
            await Clients.Group(gameCode).SendAsync("PlayerAnswered", new
            {
                PlayerId = player.Id,
                PlayerName = player.Name
            });

            // Check if all players have answered
            var activePlayers = gameRoom.Players.Where(p => p.Status != PlayerStatus.Disconnected).Count();
            if (gameRoom.GameState.PlayersAnswered.Count >= activePlayers)
            {
                await EndQuestion(gameCode, gameRoom, question);
            }
        }
        catch (Exception ex)
        {
            await Clients.Caller.SendAsync("Error", "Failed to submit answer: " + ex.Message);
        }
    }

    private async Task EndQuestion(string gameCode, Models.Game.GameRoom gameRoom, Models.Questions.QuestionCard question)
    {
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
                AnswerText = question.Answers[pa.Value].Text,
                IsCorrect = pa.Value == question.CorrectAnswerIndex
            }).ToList(),
            UpdatedScores = gameRoom.Players.Select(p => new
            {
                PlayerId = p.Id,
                PlayerName = p.Name,
                Score = p.Score
            }).ToList()
        };

        await Clients.Group(gameCode).SendAsync("QuestionEnded", results);

        // Wait 5 seconds then advance turn
        await Task.Delay(5000);

        await _gameService.AdvanceTurnAsync(gameCode);
        var updatedGameRoom = await _gameService.GetGameStatusAsync(gameCode);
        var currentPlayer = await _gameService.GetCurrentPlayerAsync(gameCode);

        await Clients.Group(gameCode).SendAsync("TurnStarted", new
        {
            CurrentPlayerId = currentPlayer?.Id,
            TimeLimit = 60,
            Phase = "SelectingQuestion"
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
} 