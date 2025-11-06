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
    private readonly IValidationService _validationService;
    private readonly IGameStateService _gameStateService;
    private readonly ITimerService _timerService;
    private readonly InMemoryStorage _storage;
    private readonly ILogger<GameHub> _logger;
    private readonly IConfiguration _configuration;
    private readonly IGameStateLogger _gameStateLogger;

    public GameHub(IGameService gameService, IPlayerService playerService, 
                   IQuestionService questionService, IValidationService validationService,
                   IGameStateService gameStateService, ITimerService timerService,
                   InMemoryStorage storage, ILogger<GameHub> logger, IConfiguration configuration,
                   IGameStateLogger gameStateLogger)
    {
        _gameService = gameService;
        _playerService = playerService;
        _questionService = questionService;
        _validationService = validationService;
        _gameStateService = gameStateService;
        _timerService = timerService;
        _storage = storage;
        _logger = logger;
        _configuration = configuration;
        _gameStateLogger = gameStateLogger;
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

    public override async Task OnConnectedAsync()
    {
        _logger.LogInformation($"Client connected: {Context.ConnectionId}");
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        _logger.LogInformation($"=== DISCONNECTION DETECTED ===");
        _logger.LogInformation($"Connection ID: {Context.ConnectionId}");
        _logger.LogInformation($"Exception: {exception?.Message ?? "None"}");
            _logger.LogInformation($"Exception Type: {exception?.GetType().Name ?? "None"}");
            
            var player = _storage.GetPlayerByConnectionId(Context.ConnectionId);
        if (player != null)
        {
                _logger.LogInformation($"Found player: {player.Name} (ID: {player.Id}) in game: {player.GameRoomId}");
                _logger.LogInformation($"Player status: {player.Status}");
                _logger.LogInformation($"Player last activity: {player.LastActivity}");
                
                // Log player disconnection
                await _gameStateLogger.LogPlayerDisconnectedAsync(player.GameRoomId, player, exception?.Message ?? "Connection lost");
                
                // Use the new game state service to handle disconnection
                await _gameStateService.HandlePlayerDisconnection(player.GameRoomId, player.Id);
                _logger.LogInformation($"Disconnection handling completed for player {player.Name}");
        }
        else
        {
            _logger.LogWarning($"No player found for connection ID: {Context.ConnectionId}");
                _logger.LogInformation($"Total players in storage: {_storage.GetAllPlayers().Count}");
                _logger.LogInformation($"Players with connection IDs: {string.Join(", ", _storage.GetAllPlayers().Where(p => !string.IsNullOrEmpty(p.ConnectionId)).Select(p => $"{p.Name}({p.ConnectionId})"))}");
        }
        
        _logger.LogInformation($"=== END DISCONNECTION LOG ===");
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
    public async Task CreateGame(string creatorName, string gameName = "", int maxPlayers = 4, bool isPublic = true)
    {
        try
        {
            // Get the authenticated user ID from the JWT token
            var userId = Context.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            
            // Validate the request
            var validation = _validationService.ValidateGameCreation(new Models.DTOs.CreateGameRequest
            {
                CreatorName = creatorName,
                GameName = gameName,
                MaxPlayers = maxPlayers,
                IsPublic = isPublic
            });

            if (!validation.IsValid)
            {
                await Clients.Caller.SendAsync("Error", $"Validation failed: {validation.ErrorMessage}");
                return;
            }

            var gameRoom = await _gameService.CreateGameAsync(creatorName, gameName, maxPlayers, isPublic, userId);
            var creator = gameRoom.Players.First();
            
            await _playerService.SetPlayerConnectionAsync(creator.Id, Context.ConnectionId);
            await Groups.AddToGroupAsync(Context.ConnectionId, gameRoom.Code);
            
            // Log game creation
            await _gameStateLogger.LogGameCreatedAsync(gameRoom, userId ?? "");
            
            // Convert to DTO to include full category objects (empty for regular game creation)
            var gameRoomDto = await MapToGameRoomDtoAsync(gameRoom);
            
            await Clients.Caller.SendAsync("GameCreated", new
            {
                GameCode = gameRoom.Code,
                Player = creator,
                GameRoom = gameRoomDto
            });
        }
        catch (Exception ex)
        {
            await Clients.Caller.SendAsync("Error", "Failed to create game: " + ex.Message);
        }
    }

    public async Task CreateGameWithCategories(string creatorName, int[] categoryIds, string gameName = "", int maxPlayers = 4, bool isPublic = true)
    {
        try
        {
            // Get the authenticated user ID from the JWT token
            var userId = Context.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            
            // Validate the request
            var validation = _validationService.ValidateGameCreationWithCategories(new Models.DTOs.CreateGameWithCategoriesRequest
            {
                GameName = gameName,
                CategoryIds = categoryIds,
                MaxPlayers = maxPlayers,
                IsPublic = isPublic
            });

            if (!validation.IsValid)
            {
                await Clients.Caller.SendAsync("Error", $"Validation failed: {validation.ErrorMessage}");
                return;
            }

            var gameRoom = await _gameService.CreateGameWithCategoriesAsync(creatorName, categoryIds, gameName, maxPlayers, isPublic, userId);
            var creator = gameRoom.Players.First();
            
            await _playerService.SetPlayerConnectionAsync(creator.Id, Context.ConnectionId);
            await Groups.AddToGroupAsync(Context.ConnectionId, gameRoom.Code);
            
            // Convert to DTO to include full category objects
            var gameRoomDto = await MapToGameRoomDtoAsync(gameRoom);
            
            await Clients.Caller.SendAsync("GameCreated", new
            {
                GameCode = gameRoom.Code,
                Player = creator,
                GameRoom = gameRoomDto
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
            _logger.LogInformation($"JoinGame attempt: {playerName} trying to join {gameCode}");
            
            // Get the authenticated user ID from the JWT token
            var userId = Context.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            
            // Check if game is available for joining (including grace period check)
            var isAvailable = await _gameService.IsGameAvailableForJoiningAsync(gameCode);
            _logger.LogInformation($"JoinGame: Game {gameCode} availability check result: {isAvailable}");
            if (!isAvailable)
            {
                _logger.LogWarning($"JoinGame: Game {gameCode} not available for joining");
                await Clients.Caller.SendAsync("Error", "Game is not available for joining. It may be full, already started, or the creator has disconnected.");
                return;
            }
            
            // Since we remove players on disconnect, all joins are treated the same
            var validation = _validationService.ValidatePlayerJoin(gameCode, playerName);
            _logger.LogInformation($"Join validation for {playerName}: IsValid={validation.IsValid}, Errors={string.Join(", ", validation.Errors)}");
            
            if (!validation.IsValid)
            {
                await Clients.Caller.SendAsync("Error", $"Cannot join game: {validation.ErrorMessage}");
                return;
            }
            
            var gameRoom = await _gameService.JoinGameAsync(gameCode, playerName, userId);
            if (gameRoom == null)
            {
                await Clients.Caller.SendAsync("Error", "Could not join game. Game may be full or already started.");
                return;
            }
            
            var newPlayer = gameRoom.Players.Last();
            await _playerService.SetPlayerConnectionAsync(newPlayer.Id, Context.ConnectionId);
                        await Groups.AddToGroupAsync(Context.ConnectionId, gameCode);
                        
            _logger.LogInformation($"Player {newPlayer.Name} (ID: {newPlayer.Id}) joined game {gameCode}");

            // Log player join
            await _gameStateLogger.LogPlayerJoinedAsync(gameRoom, newPlayer);

            // Convert to DTO to include full category objects
            var gameRoomDto = await MapToGameRoomDtoAsync(gameRoom);

            // Notify all players about the new player and send updated game room
            _logger.LogInformation($"Sending PlayerJoined event to group {gameCode} for player {newPlayer.Name}");
            await Clients.Group(gameCode).SendAsync("PlayerJoined", newPlayer);
                        
            // Send updated game room to all players (including the new player)
            var currentPlayer = await _gameService.GetCurrentPlayerAsync(gameCode);
            var categoriesWithQuestions = await GetCategoriesWithQuestionsAsync(gameRoom.SelectedCategories, gameCode);
            
            _logger.LogInformation($"Sending GameRoomUpdated event to group {gameCode} with {gameRoomDto.SelectedCategories.Count} categories");
            await Clients.Group(gameCode).SendAsync("GameRoomUpdated", new
            {
                GameRoom = gameRoomDto,
                CurrentPlayer = currentPlayer,
                CategoriesWithQuestions = categoriesWithQuestions
            });
                        
            // Send current game state to the new player
            var gameJoinedData = new
            {
                Player = newPlayer,
                GameRoom = gameRoomDto
            };

            // If game is in progress, include current phase and active question
            if (gameRoom.Status == GameStatus.InProgress)
            {
                var currentPhase = gameRoom.GameState.CurrentPhase.ToString();
                object? activeQuestion = null;

                // If there's an active question, include it
                if (gameRoom.GameState.CurrentQuestionId.HasValue && 
                    gameRoom.GameState.CurrentPhase == TurnPhase.AnsweringQuestion)
                {
                    var question = _questionService.GetQuestionById(gameRoom.GameState.CurrentQuestionId.Value);
                    if (question != null)
                    {
                        activeQuestion = new
                        {
                            Id = question.Id,
                            CategoryId = question.CategoryId,
                            Question = question.Question,
                            Answers = question.Answers.Select(a => new { Id = a.Id, Text = a.Text, IsCorrect = a.IsCorrect }).ToList(),
                            CorrectAnswerIndex = question.CorrectAnswerIndex,
                            Points = question.Points,
                            IsUsed = true
                        };
                    }
                }

                await Clients.Caller.SendAsync("GameJoined", new
                {
                    Player = newPlayer,
                    GameRoom = gameRoomDto,
                    CurrentPhase = currentPhase,
                    ActiveQuestion = activeQuestion
                });
            }
            else if (gameRoom.Status == GameStatus.Ended)
            {
                // Calculate final scores and rankings for ended game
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

                // Create game end results with phase field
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

                await Clients.Caller.SendAsync("GameJoined", new
                {
                    Player = newPlayer,
                    GameRoom = gameRoomDto,
                    CurrentPhase = "Ended",
                    GameEndResults = gameEndResults
                });
            }
            else
            {
                await Clients.Caller.SendAsync("GameJoined", gameJoinedData);
            }

            // If the game is in progress, send current turn information to the rejoining player
            if (gameRoom.Status == GameStatus.InProgress)
            {
                _logger.LogInformation($"Sending current turn state to rejoining player {newPlayer.Name}");
                
                // Send current turn information
                await Clients.Caller.SendAsync("TurnStarted", new
                {
                    CurrentPlayerId = gameRoom.GameState.CurrentPlayerId,
                    TimeLimit = 60,
                    Phase = gameRoom.GameState.CurrentPhase.ToString(),
                    PlayerContinues = false
                });

                // If there's an active question, send it too
                if (gameRoom.GameState.CurrentQuestionId.HasValue && 
                    gameRoom.GameState.CurrentPhase == TurnPhase.AnsweringQuestion)
                {
                    var question = _questionService.GetQuestionById(gameRoom.GameState.CurrentQuestionId.Value);
                    if (question != null)
                    {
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

                        await Clients.Caller.SendAsync("QuestionSelected", questionForClients);
                    }
                }
            }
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
                                      .Select(c => new
                                      {
                                          Id = c!.Id,
                                          Name = c.Name,
                                          Description = c.Description,
                                          ImageFileName = c.Image,
                                          ImageUrl = GetImageUrl(c.Image)
                                      })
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
            var player = _storage.GetPlayerByConnectionId(Context.ConnectionId);
            if (player == null)
            {
                await Clients.Caller.SendAsync("Error", "Player not found");
                return;
            }
            
            // Validate the request
            var validation = _validationService.ValidateGameStart(gameCode, player.Id);
            if (!validation.IsValid)
            {
                await Clients.Caller.SendAsync("Error", $"Cannot start game: {validation.ErrorMessage}");
                return;
            }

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
                
                // Log game start
                await _gameStateLogger.LogGameStartedAsync(gameRoom);
                
                // Convert to DTO to include full category objects instead of IDs
                var gameRoomDto = await MapToGameRoomDtoAsync(gameRoom);
                
                // Get categories with questions for the selected categories
                var categoriesWithQuestions = await GetCategoriesWithQuestionsAsync(gameRoom.SelectedCategories, gameCode);
                
                await Clients.Group(gameCode).SendAsync("GameStarted", new
                {
                    GameRoom = gameRoomDto,
                    CurrentPlayer = currentPlayer,
                    CategoriesWithQuestions = categoriesWithQuestions
                });

                // Use the new game state service to start the first turn (creator starts)
                await _gameStateService.StartFirstTurn(gameCode);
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
            var player = _storage.GetPlayerByConnectionId(Context.ConnectionId);
            if (player == null)
            {
                await Clients.Caller.SendAsync("Error", "Player not found");
                return;
            }

            // Validate the question selection
            var validation = _validationService.ValidateQuestionSelection(gameCode, player.Id, questionId);
            if (!validation.IsValid)
            {
                await Clients.Caller.SendAsync("Error", $"Cannot select question: {validation.ErrorMessage}");
                return;
            }

            // Use the game state service to handle question selection
            var success = await _gameStateService.StartAnsweringPhase(gameCode, questionId);
            if (!success)
            {
                await Clients.Caller.SendAsync("Error", "Failed to start answering phase");
                return;
            }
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
            var player = _storage.GetPlayerByConnectionId(Context.ConnectionId);
            if (player == null)
            {
                await Clients.Caller.SendAsync("Error", "Player not found");
                return;
            }

            // Validate the answer submission
            var validation = _validationService.ValidateAnswerSubmission(gameCode, player.Id, answerIndex);
            if (!validation.IsValid)
            {
                await Clients.Caller.SendAsync("Error", $"Cannot submit answer: {validation.ErrorMessage}");
                return;
            }

            // Use the game state service to handle answer processing
            var success = await _gameStateService.ProcessAnswer(gameCode, player.Id, answerIndex);
            if (!success)
            {
                await Clients.Caller.SendAsync("Error", "Failed to process answer");
                return;
            }
        }
        catch (Exception ex)
        {
            await Clients.Caller.SendAsync("Error", "Failed to submit answer: " + ex.Message);
        }
    }

    public async Task LoadCategoryQuestions(string gameCode, int categoryId)
    {
        try
        {
            var player = _storage.GetPlayerByConnectionId(Context.ConnectionId);
            if (player == null)
            {
                await Clients.Caller.SendAsync("Error", "Player not found");
                return;
            }

            var gameRoom = _storage.GetGameRoom(gameCode);
            if (gameRoom == null)
            {
                await Clients.Caller.SendAsync("Error", "Game not found");
                return;
            }

            // Check if game should end (all questions used up)
            var gameEnded = await _gameStateService.CheckAndHandleGameEnd(gameCode);
            if (gameEnded)
            {
                return; // Game end event already sent
            }

            // Get questions for the category
            var questions = _questionService.GetQuestionsByCategory(categoryId);
            var questionDtos = questions.Select(q => new
            {
                Id = q.Id,
                CategoryId = q.CategoryId,
                Question = q.Question,  // Changed to match frontend JsonPropertyName
                Answers = q.Answers.Select((a, index) => new { Id = index, Text = a.Text }).ToList(),
                Points = q.Points,
                IsUsed = _questionService.IsQuestionUsed(q.Id, gameCode)
            }).ToList();

            // Send questions back to the requesting player
            await Clients.Caller.SendAsync("CategoryQuestionsLoaded", questionDtos);
        }
        catch (Exception ex)
        {
            await Clients.Caller.SendAsync("Error", "Failed to load questions: " + ex.Message);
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
                AnswerText = pa.Value >= 0 && gameRoom.GameState.CurrentQuestionId.HasValue ? 
                    _questionService.GetQuestionById(gameRoom.GameState.CurrentQuestionId.Value)?.Answers[pa.Value].Text ?? "Unknown" : "No answer",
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

        if (updatedGameRoom != null)
        {
            _storage.UpdateGameRoom(updatedGameRoom);
        }

        await Clients.Group(gameCode).SendAsync("TurnStarted", new
        {
            CurrentPlayerId = currentPlayer?.Id,
            TimeLimit = 60,
            Phase = "SelectingQuestion",
            PlayerContinues = false
        });
    }

    public async Task CancelGame(string gameCode)
    {
        try
        {
            var player = _storage.GetPlayerByConnectionId(Context.ConnectionId);
            if (player == null)
            {
                await Clients.Caller.SendAsync("Error", "Player not found");
                return;
            }

            var gameRoom = _storage.GetGameRoom(gameCode);
            if (gameRoom == null)
            {
                await Clients.Caller.SendAsync("Error", "Game not found");
                return;
            }

            // Only the creator can cancel the game
            if (!player.IsCreator)
            {
                await Clients.Caller.SendAsync("Error", "Only the game creator can cancel the game");
                return;
            }

            // Can only cancel games that haven't started yet
            if (gameRoom.Status != GameStatus.Waiting)
            {
                await Clients.Caller.SendAsync("Error", "Cannot cancel a game that has already started or ended");
                return;
            }

            _logger.LogInformation($"Game {gameCode} is being cancelled by creator {player.Name}");

            // Log game cancellation
            await _gameStateLogger.LogGameCancelledAsync(gameRoom, player);

            // Notify all players in the game that it's been cancelled
            await Clients.Group(gameCode).SendAsync("GameCancelled", new
            {
                GameCode = gameCode,
                GameName = gameRoom.Name,
                CancelledBy = player.Name,
                Reason = "Game cancelled by creator",
                Timestamp = DateTime.UtcNow
            });

            // Remove all players from the SignalR group
            foreach (var gamePlayer in gameRoom.Players)
            {
                if (!string.IsNullOrEmpty(gamePlayer.ConnectionId))
                {
                    await Groups.RemoveFromGroupAsync(gamePlayer.ConnectionId, gameCode);
                }
            }

            // Remove the game from storage
            _storage.RemoveGameRoom(gameCode);

            _logger.LogInformation($"Game {gameCode} successfully cancelled and removed");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error cancelling game {gameCode}");
            await Clients.Caller.SendAsync("Error", "Failed to cancel game: " + ex.Message);
        }
    }

    public async Task LeaveGame(string gameCode)
    {
        try
        {
            var player = _storage.GetPlayerByConnectionId(Context.ConnectionId);
            if (player == null) return;

            await _gameService.LeaveGameAsync(gameCode, player.Id);
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, gameCode);
            
                // Get the updated game room after the player left
            var updatedGameRoom = _storage.GetGameRoom(gameCode);
                
            await Clients.Group(gameCode).SendAsync("PlayerLeft", player);
                
                // Send updated game room to all remaining players
                if (updatedGameRoom != null)
                {
                    var gameRoomDto = await MapToGameRoomDtoAsync(updatedGameRoom);
                    var currentPlayer = await _gameService.GetCurrentPlayerAsync(gameCode);
                    var categoriesWithQuestions = await GetCategoriesWithQuestionsAsync(updatedGameRoom.SelectedCategories, gameCode);
                    
                    await Clients.Group(gameCode).SendAsync("GameRoomUpdated", new
                    {
                        GameRoom = gameRoomDto,
                        CurrentPlayer = currentPlayer,
                        CategoriesWithQuestions = categoriesWithQuestions
                    });
                }
                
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