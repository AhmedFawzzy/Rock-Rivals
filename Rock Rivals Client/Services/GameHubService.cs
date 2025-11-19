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
    private readonly string _hubUrl = "https://4fb4599d5e72.ngrok-free.app/gamehub"; // Backend URL
    private readonly IJSRuntime _jsRuntime;
    private readonly AuthService _authService;
    private bool _isReconnecting = false;
    private int _reconnectAttempts = 0;
    private const int MAX_RECONNECT_ATTEMPTS = 5;

    // Events
    public event Action<bool>? ConnectionStateChanged; // true = connected, false = disconnected
    public event Action<GameRoom>? GameCreated;
    public event Action<Player>? PlayerJoined;
    public event Action<Player>? PlayerReconnected;
    public event Action<string>? PlayerLeft;
    public event Action<string>? PlayerDisconnected;
    public event Action<GameRoom>? GameRoomUpdated;
    public event Action<List<Category>>? CategoriesSelected;
    public event Action<GameRoom>? GameStarted;
    public event Action<string, int, bool, string>? TurnStarted; // playerId, duration, playerContinues, continuingPlayerName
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
    
    // Timer events - clients handle countdown locally, server only sends cancellation events
    public event Action<string, string>? TimerCancelled;
    public event Action? AllTimersCancelled;
    public event Action<string, string, string>? PlayerTimedOut;
    public event Action<string, string>? PhaseChanged;
    public event Action<List<Question>>? CategoryQuestionsLoaded;
    public event Action<object>? GameEnded;
    public event Action<object>? GameCancelled;
    
    // Game state restoration event - fires when a player reconnects and receives full game state
    public event Action<object>? GameStateRestored;
    
    // Auto-start timer event - fires when timer countdown updates (for UI display)
    public event Action<int>? AutoStartTimerUpdated; // Remaining seconds
    public event Action? AutoStartTimerExpired; // Fires when timer reaches 0

    public bool IsConnected => _hubConnection?.State == HubConnectionState.Connected;
    public bool IsReconnecting => _isReconnecting;
    
    public Player? CurrentPlayer { get; private set; }
    public GameRoom? CurrentGameRoom { get; private set; }
    
    // Auto-start timer state
    private System.Timers.Timer? _autoStartTimer;
    private int _autoStartRemainingSeconds = 0;
    private string? _autoStartGameCode;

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
                    
                    // Check if this is the current player rejoining (CurrentGameRoom is null but we have CurrentPlayer)
                    bool isReconnectingPlayer = CurrentPlayer != null && CurrentPlayer.Id == player.Id;
                    
                    if (CurrentGameRoom != null)
                    {
                        // Only add if player doesn't already exist (avoid duplicates)
                        if (!CurrentGameRoom.Players.Any(p => p.Id == player.Id))
                        {
                            CurrentGameRoom.Players.Add(player);
                            Console.WriteLine($"Added player to CurrentGameRoom. Total players: {CurrentGameRoom.Players.Count}");
                        }
                        else
                        {
                            Console.WriteLine($"Player {player.Name} already exists in CurrentGameRoom, skipping add");
                        }
                    }
                    else if (isReconnectingPlayer)
                    {
                        // This is the reconnecting player - GameJoined event will set up the full game room
                        Console.WriteLine($"PlayerJoined: Reconnecting player {player.Name} - waiting for GameJoined event to restore full game state");
                    }
                    else
                    {
                        // CurrentGameRoom is null and this is not the current player
                        // This shouldn't happen normally, but log it
                        Console.WriteLine($"PlayerJoined: CurrentGameRoom is null and player {player.Name} is not the current player");
                    }
                    
                    // Always invoke the event so UI can update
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

        _hubConnection.On<object>("PlayerReconnected", (data) =>
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var json = JsonSerializer.Serialize(data);
            Console.WriteLine($"PlayerReconnected raw data: {json}");
            
            try
            {
                var player = JsonSerializer.Deserialize<Player>(json, options);
                if (player != null)
                {
                    Console.WriteLine($"PlayerReconnected event received: {player.Name} (ID: {player.Id})");
                    if (CurrentGameRoom != null)
                    {
                        // Update player in the game room if they already exist, otherwise add them
                        var existingPlayer = CurrentGameRoom.Players.FirstOrDefault(p => p.Id == player.Id);
                        if (existingPlayer != null)
                        {
                            // Update existing player
                            var index = CurrentGameRoom.Players.IndexOf(existingPlayer);
                            CurrentGameRoom.Players[index] = player;
                        }
                        else
                        {
                            CurrentGameRoom.Players.Add(player);
                        }
                        Console.WriteLine($"Updated player in CurrentGameRoom. Total players: {CurrentGameRoom.Players.Count}");
                    }
                    PlayerReconnected?.Invoke(player);
                }
                else
                {
                    Console.WriteLine("Failed to deserialize PlayerReconnected data");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error deserializing PlayerReconnected data: {ex.Message}");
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
                    
                    // Update current player and game room
                    // Note: When reconnecting, the player ID may be different (new player created)
                    // but the game room should have the full current state
                    var wasReconnecting = CurrentPlayer != null && CurrentGameRoom != null && 
                                         CurrentGameRoom.Code == gameData.GameRoom.Code &&
                                         CurrentPlayer.Id != gameData.Player.Id;
                    
                    if (wasReconnecting && CurrentPlayer != null)
                    {
                        Console.WriteLine($"GameJoined: Player reconnected - old ID: {CurrentPlayer.Id}, new ID: {gameData.Player.Id}");
                    }
                    
                    CurrentPlayer = gameData.Player;
                    CurrentGameRoom = gameData.GameRoom;
                    
                    Console.WriteLine($"GameJoined: Game state restored - Player: {CurrentPlayer.Name}, GameCode: {CurrentGameRoom.Code}, Players: {CurrentGameRoom.Players.Count}");
                    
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
                // Stop auto-start timer when game starts
                StopAutoStartTimer();
                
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
            var duration = jsonDoc.RootElement.TryGetProperty("duration", out var durationElement) ? durationElement.GetInt32() : timeLimit;
            var playerContinues = jsonDoc.RootElement.TryGetProperty("playerContinues", out var playerContinuesElement) ? playerContinuesElement.GetBoolean() : false;
            var continuingPlayerName = jsonDoc.RootElement.TryGetProperty("continuingPlayerName", out var continuingPlayerNameElement) ? continuingPlayerNameElement.GetString() : "";
            TurnStarted?.Invoke(currentPlayerId ?? "", duration, playerContinues, continuingPlayerName ?? "");
        });

        _hubConnection.On<object>("QuestionSelected", (data) =>
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var json = JsonSerializer.Serialize(data);
            Console.WriteLine($"QuestionSelected raw data: {json}");
            
            try
            {
                var jsonDoc = JsonDocument.Parse(json);
                var root = jsonDoc.RootElement;
                
                var question = new Question
                {
                    Id = root.TryGetProperty("id", out var id) ? id.GetInt32() : 0,
                    CategoryId = root.TryGetProperty("categoryId", out var catId) ? catId.GetInt32() : 0,
                    QuestionText = root.TryGetProperty("question", out var q) ? q.GetString() ?? "" : "",
                    Answers = root.TryGetProperty("answers", out var answers) ? 
                             JsonSerializer.Deserialize<List<Answer>>(answers.GetRawText(), options) ?? new() : new(),
                    CorrectAnswerIndex = root.TryGetProperty("correctAnswerIndex", out var correctIdx) ? correctIdx.GetInt32() : 0,
                    Points = root.TryGetProperty("points", out var points) ? points.GetInt32() : 100,
                    IsUsed = root.TryGetProperty("isUsed", out var isUsed) ? isUsed.GetBoolean() : true,
                    CurrentPlayerId = root.TryGetProperty("currentPlayerId", out var currentPlayerId) ? currentPlayerId.GetString() ?? "" :
                                     CurrentGameRoom?.CurrentPlayerId ?? "",
                    Duration = root.TryGetProperty("duration", out var duration) ? duration.GetInt32() : 15 // Duration for first player to answer
                };
                
                Console.WriteLine($"QuestionSelected: Question {question.Id} - {question.QuestionText}, Duration: {question.Duration}s");
                QuestionSelected?.Invoke(question);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error deserializing QuestionSelected data: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                Console.WriteLine($"Raw data: {json}");
                Error?.Invoke($"Failed to process question selection: {ex.Message}");
            }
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
                    // Don't manually modify CurrentGameRoom here - let GameRoomUpdated handle state updates
                    // GameRoomUpdated will be sent immediately after PlayerDisconnected with the correct player list
                    // This ensures all clients see the same state and avoids race conditions
                    Console.WriteLine($"GameHubService: Player {player.Name} disconnected. Waiting for GameRoomUpdated to sync state.");
                    
                    // Still invoke the event for UI notifications, but don't modify state
                    PlayerDisconnected?.Invoke(player.Id);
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
                var jsonDoc = JsonDocument.Parse(json);
                var gameRoomJson = jsonDoc.RootElement.GetProperty("gameRoom").GetRawText();
                var updatedGameRoom = JsonSerializer.Deserialize<GameRoom>(gameRoomJson, options);
                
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

        // Timer cancellation events (clients handle countdown locally, server only sends cancellation)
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

        _hubConnection.On<object>("GameCancelled", (data) =>
        {
            var json = JsonSerializer.Serialize(data);
            Console.WriteLine($"GameCancelled raw data: {json}");
            
            try
            {
                // Clear the current game state when game is cancelled
                CurrentPlayer = null;
                CurrentGameRoom = null;
                // Stop auto-start timer if running
                StopAutoStartTimer();
                Console.WriteLine("GameHubService: Game cancelled, state cleared");
                GameCancelled?.Invoke(data);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error processing GameCancelled data: {ex.Message}");
            }
        });

        // Game state restoration event - received when a player reconnects to an in-progress game
        _hubConnection.On<object>("GameStateRestored", (data) =>
        {
            var json = JsonSerializer.Serialize(data);
            Console.WriteLine($"GameStateRestored raw data: {json}");
            
            try
            {
                Console.WriteLine("GameHubService: Game state restored for reconnecting player");
                GameStateRestored?.Invoke(data);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error processing GameStateRestored data: {ex.Message}");
                Console.WriteLine($"Raw data: {json}");
            }
        });

        // Auto-start timer event - received when all players have joined
        _hubConnection.On<object>("AutoStartTimerStarted", (data) =>
        {
            var json = JsonSerializer.Serialize(data);
            Console.WriteLine($"AutoStartTimerStarted raw data: {json}");
            
            try
            {
                var jsonDoc = JsonDocument.Parse(json);
                var root = jsonDoc.RootElement;
                
                // Property names are case-sensitive - match backend casing (Duration, GameCode)
                int duration = 0;
                string gameCode = "";
                
                // Try to get Duration (capital D) first, fallback to duration (lowercase)
                if (root.TryGetProperty("Duration", out var durationElement))
                {
                    duration = durationElement.GetInt32();
                }
                else if (root.TryGetProperty("duration", out var durationElementLower))
                {
                    duration = durationElementLower.GetInt32();
                }
                else
                {
                    Console.WriteLine("Warning: Could not find 'Duration' or 'duration' property in AutoStartTimerStarted event");
                }
                
                // Try to get GameCode (capital G and C) first, fallback to gameCode (lowercase)
                if (root.TryGetProperty("GameCode", out var gameCodeElement))
                {
                    gameCode = gameCodeElement.GetString() ?? "";
                }
                else if (root.TryGetProperty("gameCode", out var gameCodeElementLower))
                {
                    gameCode = gameCodeElementLower.GetString() ?? "";
                }
                else
                {
                    Console.WriteLine("Warning: Could not find 'GameCode' or 'gameCode' property in AutoStartTimerStarted event");
                }
                
                if (duration > 0 && !string.IsNullOrEmpty(gameCode))
                {
                    Console.WriteLine($"AutoStartTimerStarted: Starting timer for game {gameCode} with duration {duration} seconds");
                    StartAutoStartTimer(gameCode, duration);
                }
                else
                {
                    Console.WriteLine($"AutoStartTimerStarted: Invalid data - duration: {duration}, gameCode: {gameCode}");
                    Error?.Invoke("Failed to start auto-start timer: Invalid timer data received");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error processing AutoStartTimerStarted data: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                Console.WriteLine($"Raw data: {json}");
                Error?.Invoke($"Failed to start auto-start timer: {ex.Message}");
            }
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

    public async Task NotifyPlayerTimeoutAsync(string gameCode)
    {
        if (_hubConnection is not null)
        {
            try
            {
                await _hubConnection.SendAsync("NotifyPlayerTimeout", gameCode);
                Console.WriteLine($"GameHubService: Notified server of player timeout for game {gameCode}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"GameHubService: Error notifying timeout: {ex.Message}");
                Error?.Invoke($"Failed to notify timeout: {ex.Message}");
            }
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

    /// <summary>
    /// Starts the auto-start timer countdown. When the timer expires, automatically calls StartGameAsync.
    /// </summary>
    private void StartAutoStartTimer(string gameCode, int duration)
    {
        // Stop any existing timer
        StopAutoStartTimer();
        
        _autoStartGameCode = gameCode;
        _autoStartRemainingSeconds = duration;
        
        Console.WriteLine($"Starting auto-start timer: {duration} seconds for game {gameCode}");
        
        // Create a timer that fires every second
        _autoStartTimer = new System.Timers.Timer(1000);
        _autoStartTimer.Elapsed += (sender, e) =>
        {
            try
            {
                _autoStartRemainingSeconds--;
                
                // Notify UI of remaining time
                AutoStartTimerUpdated?.Invoke(_autoStartRemainingSeconds);
                
                Console.WriteLine($"Auto-start timer: {_autoStartRemainingSeconds} seconds remaining for game {gameCode}");
                
                if (_autoStartRemainingSeconds <= 0)
                {
                    // Save game code BEFORE stopping timer (StopAutoStartTimer clears it)
                    var savedGameCode = _autoStartGameCode;
                    
                    // Timer expired - stop the timer and start the game
                    StopAutoStartTimer();
                    Console.WriteLine($"Auto-start timer expired for game {savedGameCode}. Starting game...");
                    
                    AutoStartTimerExpired?.Invoke();
                    
                    // Call StartGameAsync - the first client whose timer expires will start the game
                    // Use Task.Run to handle async operation properly in timer callback
                    if (!string.IsNullOrEmpty(savedGameCode))
                    {
                        Console.WriteLine($"Auto-start: Preparing to call StartGameAsync for game {savedGameCode}");
                        
                        // Check if hub connection is available
                        if (_hubConnection == null)
                        {
                            Console.WriteLine("ERROR: Hub connection is null, cannot start game");
                            Error?.Invoke("Cannot start game: Connection lost");
                            return;
                        }
                        
                        if (_hubConnection.State != Microsoft.AspNetCore.SignalR.Client.HubConnectionState.Connected)
                        {
                            Console.WriteLine($"ERROR: Hub connection is not connected. State: {_hubConnection.State}");
                            Error?.Invoke("Cannot start game: Connection not established");
                            return;
                        }
                        
                        Task.Run(async () =>
                        {
                            try
                            {
                                Console.WriteLine($"Auto-start: Calling StartGameAsync for game {savedGameCode}");
                                await StartGameAsync(savedGameCode);
                                Console.WriteLine($"Auto-start: StartGameAsync successfully called for game {savedGameCode}");
                            }
                            catch (Exception ex)
                            {
                                Console.WriteLine($"ERROR calling StartGameAsync after auto-start timer: {ex.Message}");
                                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                                Error?.Invoke($"Failed to start game: {ex.Message}");
                            }
                        });
                    }
                    else
                    {
                        Console.WriteLine("ERROR: savedGameCode is null or empty, cannot start game");
                        Error?.Invoke("Cannot start game: Game code not available");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in auto-start timer callback: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
            }
        };
        
        _autoStartTimer.AutoReset = true;
        _autoStartTimer.Start();
        
        // Immediately notify UI of initial countdown
        AutoStartTimerUpdated?.Invoke(_autoStartRemainingSeconds);
        Console.WriteLine($"Auto-start timer started and will expire in {duration} seconds");
    }

    /// <summary>
    /// Stops the auto-start timer and clears the state.
    /// </summary>
    private void StopAutoStartTimer()
    {
        if (_autoStartTimer != null)
        {
            _autoStartTimer.Stop();
            _autoStartTimer.Dispose();
            _autoStartTimer = null;
            Console.WriteLine("Auto-start timer stopped");
        }
        
        _autoStartRemainingSeconds = 0;
        _autoStartGameCode = null;
    }

    /// <summary>
    /// Gets the current auto-start timer remaining seconds (for UI display).
    /// </summary>
    public int GetAutoStartTimerRemaining()
    {
        return _autoStartRemainingSeconds;
    }

    public async ValueTask DisposeAsync()
    {
        // Stop auto-start timer before disposing
        StopAutoStartTimer();
        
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