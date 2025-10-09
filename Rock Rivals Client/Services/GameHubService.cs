using Microsoft.AspNetCore.SignalR.Client;
using Rock_Rivals_Client.Models;
using Rock_Rivals_Client.Services;
using System.Text.Json;
using System;
using Microsoft.JSInterop;

namespace Rock_Rivals_Client.Services;

/// <summary>
/// GameHubService handles SignalR communication with the backend GameHub.
/// Updated to handle full category objects (with names, descriptions, images) instead of just category IDs.
/// Events that now include full category data: GameCreated, GameJoined, GameRoomUpdated, GameStarted, CategoriesSelected
/// </summary>

public class GameHubService : IAsyncDisposable
{
    private HubConnection? _hubConnection;
    private readonly string _hubUrl = "https://localhost:7298/gamehub"; // Backend URL
    private readonly IJSRuntime _jsRuntime;
    private readonly AuthService _authService;
    private bool _isReconnecting = false;
    private int _reconnectAttempts = 0;
    private const int MAX_RECONNECT_ATTEMPTS = 5;

    // Events
    public event Action<bool>? ConnectionStateChanged; // true = connected, false = disconnected
    public event Action<GameRoom>? GameCreated;
    public event Action<Player>? PlayerJoined;
    public event Action<string>? PlayerLeft;
    public event Action<string>? PlayerDisconnected;
    public event Action<GameRoom>? GameRoomUpdated;
    public event Action<List<Category>>? CategoriesSelected;
    public event Action<GameRoom>? GameStarted;
    public event Action<string, int, bool, string>? TurnStarted;
    public event Action<Question>? QuestionSelected;
    public event Action<string, string, bool, string>? PlayerAnswered;
    public event Action<object>? CorrectAnswerRevealed;
    public event Action<object>? QuestionEnded;
    public event Action<string>? Error;
    public event Action<Player>? GameJoined;
    public event Action<string, string, int>? NextPlayerTurn;
    public event Action<object>? TurnReorganized;
    public event Action? GameLeft;
    public event Action<Question, string, int>? QuestionRepeated;
    
    // New backend-driven events
    public event Action<string, string, int, DateTime>? TimerStarted;
    public event Action<string, string, int, int>? TimerUpdate; // New event for synchronized timer updates (type, playerId, remainingSeconds, maxDuration)
    public event Action<string, string>? TimerCancelled;
    public event Action? AllTimersCancelled;
    public event Action<string, string, string>? PlayerTimedOut;
    public event Action<string, string>? PhaseChanged;
    public event Action<List<Question>>? CategoryQuestionsLoaded;
    public event Action<object>? GameEnded;

    public bool IsConnected => _hubConnection?.State == HubConnectionState.Connected;
    public bool IsReconnecting => _isReconnecting;
    
    public Player? CurrentPlayer { get; private set; }
    public GameRoom? CurrentGameRoom { get; private set; }

    public GameHubService(IJSRuntime jsRuntime, AuthService authService)
    {
        _jsRuntime = jsRuntime;
        _authService = authService;
    }

    public async Task StartAsync()
    {
        var hubConnectionBuilder = new HubConnectionBuilder()
            .WithUrl(_hubUrl, options =>
            {
                // Add JWT token to the connection
                if (_authService.IsAuthenticated && !string.IsNullOrEmpty(_authService.Token))
                {
                    options.AccessTokenProvider = () => Task.FromResult(_authService.Token);
                }
            })
            .WithAutomaticReconnect(new[] { TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30) });

        _hubConnection = hubConnectionBuilder.Build();

        // Enhanced connection state handlers
        _hubConnection.Closed += async (error) =>
        {
            Console.WriteLine($"Connection closed: {error?.Message}");
            _isReconnecting = false;
            ConnectionStateChanged?.Invoke(false);
            
            // If we have game state, save it to local storage
            if (CurrentPlayer != null && CurrentGameRoom != null)
            {
                await SaveGameStateToStorage();
            }
        };

        _hubConnection.Reconnecting += (error) =>
        {
            Console.WriteLine($"Connection reconnecting: {error?.Message}");
            _isReconnecting = true;
            _reconnectAttempts++;
            ConnectionStateChanged?.Invoke(false);
            return Task.CompletedTask;
        };

        _hubConnection.Reconnected += async (connectionId) =>
        {
            Console.WriteLine($"Connection reconnected: {connectionId}");
            _isReconnecting = false;
            _reconnectAttempts = 0;
            ConnectionStateChanged?.Invoke(true);
            
            // Try to restore game state and rejoin
            await HandleReconnection();
        };

        // Register event handlers
        _hubConnection.On<object>("GameCreated", (data) =>
        {
            Console.WriteLine($"GameCreated: {JsonSerializer.Serialize(data)}");
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            try
            {
                var gameData = JsonSerializer.Deserialize<GameCreatedData>(JsonSerializer.Serialize(data), options);
                if (gameData != null)
                {
                    CurrentPlayer = gameData.Player;
                    CurrentGameRoom = gameData.GameRoom;
                    Console.WriteLine($"GameCreated: Player {gameData.Player.Name} created game with {gameData.GameRoom.SelectedCategories?.Count ?? 0} categories");
                    GameCreated?.Invoke(gameData.GameRoom);
                }
                else
                {
                    Console.WriteLine("Failed to deserialize GameCreated data");
                }
            }
            catch(Exception ex)
            {
                Console.WriteLine($"Error deserializing GameCreated data: {ex.Message}");
                Console.WriteLine($"Raw data: {JsonSerializer.Serialize(data)}");
                Error?.Invoke($"Failed to process game creation: {ex.Message}");
            }
        });

        _hubConnection.On<object>("PlayerJoined", (data) =>
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var json = JsonSerializer.Serialize(data);
            Console.WriteLine($"PlayerJoined raw data: {json}");
            
            try
            {
                var player = JsonSerializer.Deserialize<Player>(json, options);
                if (player != null)
                {
                    Console.WriteLine($"PlayerJoined event received: {player.Name} (ID: {player.Id})");
                    if (CurrentGameRoom != null)
                    {
                        CurrentGameRoom.Players.Add(player);
                        Console.WriteLine($"Added player to CurrentGameRoom. Total players: {CurrentGameRoom.Players.Count}");
                    }
                    else
                    {
                        Console.WriteLine("CurrentGameRoom is null, cannot add player");
                    }
                    PlayerJoined?.Invoke(player);
                }
                else
                {
                    Console.WriteLine("Failed to deserialize player data");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error deserializing PlayerJoined data: {ex.Message}");
            }
        });

        _hubConnection.On<object>("GameJoined", (data) =>
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var json = JsonSerializer.Serialize(data);
            Console.WriteLine($"GameJoined raw data: {json}");
            
            try
            {
                var gameData = JsonSerializer.Deserialize<GameJoinedData>(json, options);
                if (gameData != null)
                {
                    Console.WriteLine($"GameJoined: Player {gameData.Player.Name} (ID: {gameData.Player.Id}) joined game with {gameData.GameRoom.SelectedCategories?.Count ?? 0} categories");
                    if (!string.IsNullOrEmpty(gameData.CurrentPhase))
                    {
                        Console.WriteLine($"GameJoined: Current phase: {gameData.CurrentPhase}");
                    }
                    if (gameData.ActiveQuestion != null)
                    {
                        Console.WriteLine($"GameJoined: Active question included");
                    }
                    CurrentPlayer = gameData.Player;
                    CurrentGameRoom = gameData.GameRoom;
                    GameJoined?.Invoke(gameData.Player);
                }
                else
                {
                    Console.WriteLine("Failed to deserialize GameJoined data");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error deserializing GameJoined data: {ex.Message}");
                Console.WriteLine($"Raw data: {json}");
            }
        });

        _hubConnection.On<List<Category>>("CategoriesSelected", (categories) =>
        {
            Console.WriteLine($"CategoriesSelected: {categories?.Count ?? 0} categories selected");
            CategoriesSelected?.Invoke(categories);
        });

        _hubConnection.On<object>("GameStarted", (data) =>
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var json = JsonSerializer.Serialize(data);
            Console.WriteLine($"GameStarted raw data: {json}");
            
            try
            {
                var jsonDoc = JsonDocument.Parse(json);
                var gameRoomJson = jsonDoc.RootElement.GetProperty("gameRoom").GetRawText();
                var gameRoom = JsonSerializer.Deserialize<GameRoom>(gameRoomJson, options);
                if (gameRoom != null)
                {
                    CurrentGameRoom = gameRoom;
                    Console.WriteLine($"GameStarted: Game room updated with {gameRoom.SelectedCategories?.Count ?? 0} categories");
                    GameStarted?.Invoke(gameRoom);
                }
                else
                {
                    Console.WriteLine("Failed to deserialize GameStarted gameRoom data");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error deserializing GameStarted data: {ex.Message}");
                Console.WriteLine($"Raw data: {json}");
            }
        });

        _hubConnection.On<object>("TurnStarted", (data) =>
        {
            var json = JsonSerializer.Serialize(data);
            var jsonDoc = JsonDocument.Parse(json);
            var currentPlayerId = jsonDoc.RootElement.GetProperty("currentPlayerId").GetString();
            var timeLimit = jsonDoc.RootElement.GetProperty("timeLimit").GetInt32();
            var playerContinues = jsonDoc.RootElement.TryGetProperty("playerContinues", out var playerContinuesElement) ? playerContinuesElement.GetBoolean() : false;
            var continuingPlayerName = jsonDoc.RootElement.TryGetProperty("continuingPlayerName", out var continuingPlayerNameElement) ? continuingPlayerNameElement.GetString() : "";
            TurnStarted?.Invoke(currentPlayerId ?? "", timeLimit, playerContinues, continuingPlayerName ?? "");
        });

        _hubConnection.On<object>("QuestionSelected", (data) =>
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var json = JsonSerializer.Serialize(data);
            var jsonDoc = JsonDocument.Parse(json);
            var question = new Question
            {
                Id = jsonDoc.RootElement.GetProperty("id").GetInt32(),
                QuestionText = jsonDoc.RootElement.GetProperty("question").GetString() ?? "",
                Answers = JsonSerializer.Deserialize<List<Answer>>(jsonDoc.RootElement.GetProperty("answers").GetRawText(), options) ?? new(),
                CurrentPlayerId = jsonDoc.RootElement.GetProperty("currentPlayerId").GetString() ?? ""
            };
            QuestionSelected?.Invoke(question);
        });

        _hubConnection.On<object>("PlayerAnswered", (data) =>
        {
            var json = JsonSerializer.Serialize(data);
            var jsonDoc = JsonDocument.Parse(json);
            var playerId = jsonDoc.RootElement.GetProperty("playerId").GetString() ?? "";
            var playerName = jsonDoc.RootElement.GetProperty("playerName").GetString() ?? "";
            var isCorrect = jsonDoc.RootElement.GetProperty("isCorrect").GetBoolean();
            var message = jsonDoc.RootElement.GetProperty("message").GetString() ?? "";
            PlayerAnswered?.Invoke(playerId, playerName, isCorrect, message);
        });

        _hubConnection.On<object>("CorrectAnswerRevealed", (data) =>
        {
            CorrectAnswerRevealed?.Invoke(data);
        });

        _hubConnection.On<object>("QuestionEnded", (results) =>
        {
            QuestionEnded?.Invoke(results);
        });

        _hubConnection.On<object>("PlayerLeft", (data) =>
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var json = JsonSerializer.Serialize(data);
            
            try
            {
                var player = JsonSerializer.Deserialize<Player>(json, options);
                if (player != null)
                {
                    if (CurrentGameRoom != null)
                    {
                        CurrentGameRoom.Players.RemoveAll(p => p.Id == player.Id);
                    }
                    PlayerLeft?.Invoke(player.Id);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error deserializing PlayerLeft data: {ex.Message}");
            }
        });

        _hubConnection.On<object>("PlayerDisconnected", (data) =>
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var json = JsonSerializer.Serialize(data);
            Console.WriteLine($"PlayerDisconnected raw data: {json}");
            
            try
            {
                var player = JsonSerializer.Deserialize<Player>(json, options);
                if (player != null)
                {
                    if (CurrentGameRoom != null)
                    {
                        CurrentGameRoom.Players.RemoveAll(p => p.Id == player.Id);
                        Console.WriteLine($"GameHubService: Player {player.Name} disconnected and removed from CurrentGameRoom. Total players: {CurrentGameRoom.Players.Count}");
                    }
                    PlayerDisconnected?.Invoke(player.Id); // Still invoke with ID for existing subscribers
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error deserializing PlayerDisconnected data: {ex.Message}");
                Console.WriteLine($"Raw data: {json}");
            }
        });

        _hubConnection.On<object>("GameRoomUpdated", (data) =>
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var json = JsonSerializer.Serialize(data);
            Console.WriteLine($"GameRoomUpdated raw data: {json}");
            
            try
            {
                var updatedGameRoom = JsonSerializer.Deserialize<GameRoom>(json, options);
                
                if (updatedGameRoom != null)
                {
                    CurrentGameRoom = updatedGameRoom;
                    Console.WriteLine($"GameHubService: Game room updated. Total players: {CurrentGameRoom.Players.Count}");
                    Console.WriteLine($"Players: {string.Join(", ", CurrentGameRoom.Players.Select(p => $"{p.Name}({p.Id})"))}");
                    Console.WriteLine($"Categories: {CurrentGameRoom.SelectedCategories?.Count ?? 0} categories available");
                    GameRoomUpdated?.Invoke(updatedGameRoom);
                }
                else
                {
                    Console.WriteLine("Failed to deserialize GameRoomUpdated data");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error deserializing GameRoomUpdated data: {ex.Message}");
                Console.WriteLine($"Raw data: {json}");
            }
        });

        _hubConnection.On<string>("Error", (message) =>
        {
            Error?.Invoke(message);
        });

        _hubConnection.On<string>("GameLeft", (message) =>
        {
            Console.WriteLine("GameHubService: GameLeft event received from server");
            // Clear the current game state when leaving
            CurrentPlayer = null;
            CurrentGameRoom = null;
            Console.WriteLine("GameHubService: Game state cleared, invoking GameLeft event");
            GameLeft?.Invoke();
        });

        _hubConnection.On<object>("NextPlayerTurn", (data) =>
        {
            var json = JsonSerializer.Serialize(data);
            var jsonDoc = JsonDocument.Parse(json);
            var playerId = jsonDoc.RootElement.GetProperty("playerId").GetString() ?? "";
            var playerName = jsonDoc.RootElement.GetProperty("playerName").GetString() ?? "";
            var timeLimit = jsonDoc.RootElement.GetProperty("timeLimit").GetInt32();
            NextPlayerTurn?.Invoke(playerId, playerName, timeLimit);
        });

        _hubConnection.On<object>("TurnReorganized", (data) =>
        {
            TurnReorganized?.Invoke(data);
        });

        _hubConnection.On<object>("QuestionRepeated", (data) =>
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var json = JsonSerializer.Serialize(data);
            var jsonDoc = JsonDocument.Parse(json);
            var question = new Question
            {
                Id = jsonDoc.RootElement.GetProperty("questionId").GetInt32(),
                QuestionText = jsonDoc.RootElement.GetProperty("question").GetString() ?? "",
                Answers = JsonSerializer.Deserialize<List<Answer>>(jsonDoc.RootElement.GetProperty("answers").GetRawText(), options) ?? new(),
                CurrentPlayerId = jsonDoc.RootElement.GetProperty("currentPlayerId").GetString() ?? ""
            };
            var playerName = jsonDoc.RootElement.GetProperty("playerName").GetString() ?? "";
            var repeatCount = jsonDoc.RootElement.GetProperty("repeatCount").GetInt32();
            QuestionRepeated?.Invoke(question, playerName, repeatCount);
        });

        // New backend-driven events
        _hubConnection.On<object>("TimerStarted", (data) =>
        {
            var json = JsonSerializer.Serialize(data);
            var jsonDoc = JsonDocument.Parse(json);
            var type = jsonDoc.RootElement.GetProperty("type").GetString() ?? "";
            var playerId = jsonDoc.RootElement.GetProperty("playerId").GetString() ?? "";
            var duration = jsonDoc.RootElement.GetProperty("duration").GetInt32();
            var startTime = jsonDoc.RootElement.GetProperty("startTime").GetDateTime();
            TimerStarted?.Invoke(type, playerId, duration, startTime);
        });

        _hubConnection.On<object>("TimerUpdate", (data) =>
        {
            var json = JsonSerializer.Serialize(data);
            var jsonDoc = JsonDocument.Parse(json);
            var type = jsonDoc.RootElement.GetProperty("type").GetString() ?? "";
            var playerId = jsonDoc.RootElement.GetProperty("playerId").GetString() ?? "";
            var remainingSeconds = jsonDoc.RootElement.GetProperty("remainingSeconds").GetInt32();
            var maxDuration = jsonDoc.RootElement.GetProperty("maxDuration").GetInt32();
            TimerUpdate?.Invoke(type, playerId, remainingSeconds, maxDuration);
        });

        _hubConnection.On<object>("TimerCancelled", (data) =>
        {
            var json = JsonSerializer.Serialize(data);
            var jsonDoc = JsonDocument.Parse(json);
            var type = jsonDoc.RootElement.GetProperty("type").GetString() ?? "";
            var playerId = jsonDoc.RootElement.GetProperty("playerId").GetString() ?? "";
            TimerCancelled?.Invoke(type, playerId);
        });

        _hubConnection.On("AllTimersCancelled", () =>
        {
            AllTimersCancelled?.Invoke();
        });

        _hubConnection.On<object>("PlayerTimedOut", (data) =>
        {
            var json = JsonSerializer.Serialize(data);
            var jsonDoc = JsonDocument.Parse(json);
            var playerId = jsonDoc.RootElement.GetProperty("playerId").GetString() ?? "";
            var type = jsonDoc.RootElement.GetProperty("type").GetString() ?? "";
            var message = jsonDoc.RootElement.GetProperty("message").GetString() ?? "";
            PlayerTimedOut?.Invoke(playerId, type, message);
        });

        _hubConnection.On<object>("PhaseChanged", (data) =>
        {
            var json = JsonSerializer.Serialize(data);
            var jsonDoc = JsonDocument.Parse(json);
            var oldPhase = jsonDoc.RootElement.GetProperty("oldPhase").GetString() ?? "";
            var newPhase = jsonDoc.RootElement.GetProperty("newPhase").GetString() ?? "";
            PhaseChanged?.Invoke(oldPhase, newPhase);
        });

        _hubConnection.On<List<Question>>("CategoryQuestionsLoaded", (questions) =>
        {
            CategoryQuestionsLoaded?.Invoke(questions);
        });

        _hubConnection.On<object>("GameEnded", (data) =>
        {
            GameEnded?.Invoke(data);
        });

        try
        {
        await _hubConnection.StartAsync();
            Console.WriteLine($"Successfully connected to SignalR hub at {_hubUrl}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to connect to SignalR hub: {ex.Message}");
            Error?.Invoke($"Connection failed: {ex.Message}");
            throw;
        }
    }

    public async Task CreateGameAsync(string creatorName, string gameName = "", int maxPlayers = 4, bool isPublic = true)
    {
        if (_hubConnection is not null)
        {
            await _hubConnection.SendAsync("CreateGame", creatorName, gameName, maxPlayers, isPublic);
        }
    }

    public async Task CreateGameWithCategoriesAsync(string creatorName, int[] categoryIds, string gameName = "", int maxPlayers = 4, bool isPublic = true)
    {
        if (_hubConnection is not null)
        {
            await _hubConnection.SendAsync("CreateGameWithCategories", creatorName, categoryIds, gameName, maxPlayers, isPublic);
        }
    }

    public async Task JoinGameAsync(string gameCode, string playerName)
    {
        if (_hubConnection is not null)
        {
            await _hubConnection.SendAsync("JoinGame", gameCode, playerName);
        }
    }

    public async Task SelectCategoriesAsync(string gameCode, int[] categoryIds)
    {
        if (_hubConnection is not null)
        {
            await _hubConnection.SendAsync("SelectCategories", gameCode, categoryIds);
        }
    }

    public async Task StartGameAsync(string gameCode)
    {
        if (_hubConnection is not null)
        {
            await _hubConnection.SendAsync("StartGame", gameCode);
        }
    }

    public async Task SelectQuestionAsync(string gameCode, int questionId)
    {
        if (_hubConnection is not null)
        {
            await _hubConnection.SendAsync("SelectQuestion", gameCode, questionId);
        }
    }

    public async Task SubmitAnswerAsync(string gameCode, int answerIndex)
    {
        if (_hubConnection is not null)
        {
            await _hubConnection.SendAsync("SubmitAnswer", gameCode, answerIndex);
        }
    }

    public async Task LeaveGameAsync(string gameCode)
    {
        if (_hubConnection is not null)
        {
            await _hubConnection.SendAsync("LeaveGame", gameCode);
        }
        // Don't clear CurrentPlayer and CurrentGameRoom here - let the GameLeft event handle it
    }

    public async Task LoadCategoryQuestionsAsync(string gameCode, int categoryId)
    {
        if (_hubConnection is not null)
        {
            await _hubConnection.SendAsync("LoadCategoryQuestions", gameCode, categoryId);
        }
    }

    private async Task SaveGameStateToStorage()
    {
        try
        {
            if (CurrentPlayer != null && CurrentGameRoom != null)
            {
                var gameState = new
                {
                    Player = CurrentPlayer,
                    GameRoom = CurrentGameRoom,
                    Timestamp = DateTime.UtcNow
                };
                var json = JsonSerializer.Serialize(gameState);
                await _jsRuntime.InvokeVoidAsync("localStorage.setItem", "rockRivalsGameState", json);
                Console.WriteLine("Game state saved to local storage");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to save game state: {ex.Message}");
        }
    }

    private async Task<bool> LoadGameStateFromStorage()
    {
        try
        {
            var json = await _jsRuntime.InvokeAsync<string>("localStorage.getItem", "rockRivalsGameState");
            if (!string.IsNullOrEmpty(json))
            {
                var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                using var document = JsonDocument.Parse(json);
                var root = document.RootElement;
                
                // Check if the saved state is recent (within last 30 minutes)
                if (root.TryGetProperty("timestamp", out var timestampElement))
                {
                    var timestamp = timestampElement.GetDateTime();
                    if (DateTime.UtcNow - timestamp > TimeSpan.FromMinutes(30))
                    {
                        Console.WriteLine("Saved game state is too old, ignoring");
                        await ClearGameStateFromStorage();
                        return false;
                    }
                }

                // Restore player and game room
                if (root.TryGetProperty("player", out var playerElement))
                {
                    CurrentPlayer = JsonSerializer.Deserialize<Player>(playerElement.GetRawText(), options);
                }
                
                if (root.TryGetProperty("gameRoom", out var gameRoomElement))
                {
                    CurrentGameRoom = JsonSerializer.Deserialize<GameRoom>(gameRoomElement.GetRawText(), options);
                }

                Console.WriteLine($"Game state loaded: Player={CurrentPlayer?.Name}, GameCode={CurrentGameRoom?.Code}");
                return CurrentPlayer != null && CurrentGameRoom != null;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to load game state: {ex.Message}");
        }
        return false;
    }

    private async Task ClearGameStateFromStorage()
    {
        try
        {
            await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", "rockRivalsGameState");
            Console.WriteLine("Game state cleared from local storage");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to clear game state: {ex.Message}");
        }
    }

    private async Task HandleReconnection()
    {
        try
        {
            Console.WriteLine("Handling reconnection...");
            
            // Try to load saved game state
            var hasGameState = await LoadGameStateFromStorage();
            
            if (hasGameState && CurrentPlayer != null && CurrentGameRoom != null)
            {
                Console.WriteLine($"Attempting to rejoin game {CurrentGameRoom.Code} as {CurrentPlayer.Name}");
                
                // Try to rejoin the game
                await JoinGameAsync(CurrentGameRoom.Code, CurrentPlayer.Name);
                
                // Clear the stored state after successful rejoin attempt
                await Task.Delay(2000); // Give time for rejoin to process
                await ClearGameStateFromStorage();
            }
            else
            {
                Console.WriteLine("No valid game state found for reconnection");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error during reconnection: {ex.Message}");
        }
    }

    public async Task CheckAndReconnectAsync()
    {
        // This method can be called manually to check for saved game state and reconnect
        // Useful for when the app starts up
        try
        {
            if (IsConnected)
            {
                var hasGameState = await LoadGameStateFromStorage();
                if (hasGameState)
                {
                    await HandleReconnection();
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error during manual reconnection check: {ex.Message}");
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_hubConnection is not null)
        {
            await _hubConnection.DisposeAsync();
        }
    }

    private class GameCreatedData
    {
        public string GameCode { get; set; } = string.Empty;
        public Player Player { get; set; } = new();
        public GameRoom GameRoom { get; set; } = new();
    }

    private class GameJoinedData
    {
        public Player Player { get; set; } = new();
        public GameRoom GameRoom { get; set; } = new();
        public string? CurrentPhase { get; set; }
        public object? ActiveQuestion { get; set; }
    }
} 