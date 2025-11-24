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
    private readonly string _hubUrl = "https://localhost:443/gamehub"; // Backend URL
    private readonly IJSRuntime _jsRuntime;
    private readonly AuthService _authService;
    private bool _isReconnecting = false;
    private int _reconnectAttempts = 0;
    private const int MAX_RECONNECT_ATTEMPTS = 5;
    private bool _serverHandledReconnection = false; // Flag to track if server's OnConnectedAsync already handled reconnection
    private DateTime? _reconnectionStartTime = null; // Track when reconnection process started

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
    
    // Heartbeat timer to keep connection alive and detect disconnections faster
    private System.Timers.Timer? _heartbeatTimer;
    private const int HEARTBEAT_INTERVAL_SECONDS = 8; // Send heartbeat every 8 seconds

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
            // Optimized reconnect intervals: more aggressive for faster reconnection
            // Immediate, then 0.5s, 1s, 2s, 3s (max 5 attempts before giving up)
            .WithAutomaticReconnect(new[] { TimeSpan.Zero, TimeSpan.FromSeconds(0.5), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(3) });

        _hubConnection = hubConnectionBuilder.Build();

        // Enhanced connection state handlers
        _hubConnection.Closed += async (error) =>
        {
            var disconnectTime = DateTime.UtcNow;
            Console.WriteLine($"[{disconnectTime:HH:mm:ss.fff}] Connection closed: {error?.Message}");
            _isReconnecting = false;
            ConnectionStateChanged?.Invoke(false);
            
            // Stop heartbeat timer
            StopHeartbeatTimer();
            
            // If we have game state, save it to local storage
            if (CurrentPlayer != null && CurrentGameRoom != null)
            {
                await SaveGameStateToStorage();
            }
            
            // Immediately attempt manual reconnect (no delay)
            // This handles cases where connection closes gracefully but we still want to reconnect
            if (_hubConnection?.State == HubConnectionState.Disconnected)
            {
                Console.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Connection is disconnected, attempting immediate manual reconnect...");
                _ = Task.Run(async () =>
                {
                    await TryReconnectAsync();
                });
            }
        };

        _hubConnection.Reconnecting += (error) =>
        {
            var reconnectStartTime = DateTime.UtcNow;
            Console.WriteLine($"[{reconnectStartTime:HH:mm:ss.fff}] Connection reconnecting (attempt {_reconnectAttempts + 1}): {error?.Message}");
            _isReconnecting = true;
            _reconnectAttempts++;
            ConnectionStateChanged?.Invoke(false);
            return Task.CompletedTask;
        };

        _hubConnection.Reconnected += async (connectionId) =>
        {
            var reconnectTime = DateTime.UtcNow;
            Console.WriteLine($"[{reconnectTime:HH:mm:ss.fff}] Connection reconnected: {connectionId} (after {_reconnectAttempts} attempts)");
            _isReconnecting = false;
            _reconnectAttempts = 0;
            ConnectionStateChanged?.Invoke(true);
            
            // Restart heartbeat timer
            StartHeartbeatTimer();
            
            // Try to restore game state and rejoin
            await HandleReconnection();
        };
        
        // Register Pong handler for heartbeat response
        _hubConnection.On("Pong", () =>
        {
            Console.WriteLine("Heartbeat response received (Pong)");
        });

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
            Console.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] PlayerReconnected raw data: {json}");
            
            try
            {
                var player = JsonSerializer.Deserialize<Player>(json, options);
                if (player != null)
                {
                    // Check if this is the current player reconnecting
                    bool isCurrentPlayer = CurrentPlayer != null && CurrentPlayer.Id == player.Id;
                    
                    Console.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] PlayerReconnected event received: {player.Name} (ID: {player.Id}), IsCurrentPlayer: {isCurrentPlayer}");
                    
                    // If this is the current player, server has already handled reconnection
                    if (isCurrentPlayer)
                    {
                        _serverHandledReconnection = true;
                        Console.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Server already handled reconnection for current player, will skip JoinGame call");
                    }
                    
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
                    // Update player status to Disconnected instead of removing them
                    // This allows them to remain visible in the UI with a disconnected indicator
                    if (CurrentGameRoom != null)
                    {
                        var existingPlayer = CurrentGameRoom.Players.FirstOrDefault(p => p.Id == player.Id);
                        if (existingPlayer != null)
                        {
                            // Update existing player's status
                            existingPlayer.Status = player.Status; // Should be Disconnected
                            Console.WriteLine($"GameHubService: Player {player.Name} marked as disconnected. Total players: {CurrentGameRoom.Players.Count}");
                        }
                        else
                        {
                            // Player not in list, add them (shouldn't happen but handle it)
                            CurrentGameRoom.Players.Add(player);
                            Console.WriteLine($"GameHubService: Player {player.Name} added to CurrentGameRoom as disconnected. Total players: {CurrentGameRoom.Players.Count}");
                        }
                    }
                    
                    // Invoke the event for UI notifications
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
            
            // Start heartbeat timer to keep connection alive
            StartHeartbeatTimer();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to connect to SignalR hub: {ex.Message}");
            Error?.Invoke($"Connection failed: {ex.Message}");
            throw;
        }
    }
    
    /// <summary>
    /// Starts the heartbeat timer to send periodic pings to the server.
    /// This helps detect dead connections faster.
    /// </summary>
    private void StartHeartbeatTimer()
    {
        // Stop existing timer if any
        StopHeartbeatTimer();
        
        _heartbeatTimer = new System.Timers.Timer(HEARTBEAT_INTERVAL_SECONDS * 1000);
        _heartbeatTimer.Elapsed += async (sender, e) =>
        {
            if (_hubConnection?.State == HubConnectionState.Connected)
            {
                try
                {
                    await _hubConnection.SendAsync("Ping");
                    Console.WriteLine("Heartbeat sent (Ping)");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error sending heartbeat: {ex.Message}");
                }
            }
            else
            {
                // Connection is not connected, stop the timer
                StopHeartbeatTimer();
            }
        };
        _heartbeatTimer.AutoReset = true;
        _heartbeatTimer.Start();
        Console.WriteLine($"Heartbeat timer started (interval: {HEARTBEAT_INTERVAL_SECONDS} seconds)");
    }
    
    /// <summary>
    /// Stops the heartbeat timer.
    /// </summary>
    private void StopHeartbeatTimer()
    {
        if (_heartbeatTimer != null)
        {
            _heartbeatTimer.Stop();
            _heartbeatTimer.Dispose();
            _heartbeatTimer = null;
            Console.WriteLine("Heartbeat timer stopped");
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

    public async Task NotifyPlayerTimeoutAsync(string gameCode, string? phase = null, string? currentPlayerId = null)
    {
        if (_hubConnection is not null)
        {
            try
            {
                await _hubConnection.SendAsync("NotifyPlayerTimeout", gameCode, phase, currentPlayerId);
                Console.WriteLine($"GameHubService: Notified server of player timeout for game {gameCode}, phase: {phase ?? "null"}, currentPlayerId: {currentPlayerId ?? "null"}");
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
            var handleStartTime = DateTime.UtcNow;
            Console.WriteLine($"[{handleStartTime:HH:mm:ss.fff}] Handling reconnection...");
            
            // Reset the flag at the start of reconnection handling
            _serverHandledReconnection = false;
            _reconnectionStartTime = handleStartTime;
            
            // Try to load saved game state
            var hasGameState = await LoadGameStateFromStorage();
            
            if (hasGameState && CurrentPlayer != null && CurrentGameRoom != null)
            {
                Console.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Attempting to rejoin game {CurrentGameRoom.Code} as {CurrentPlayer.Name}");
                
                // First, quickly rejoin the SignalR group for faster reconnection
                if (_hubConnection?.State == HubConnectionState.Connected)
                {
                    try
                    {
                        await _hubConnection.SendAsync("JoinGameGroup", CurrentGameRoom.Code, CurrentPlayer.Id);
                        Console.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Quickly rejoined SignalR group for game {CurrentGameRoom.Code}");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Error joining game group: {ex.Message}");
                    }
                }
                
                // Wait up to 500ms for PlayerReconnected event (server's OnConnectedAsync may have already handled it)
                var waitStartTime = DateTime.UtcNow;
                var timeout = TimeSpan.FromMilliseconds(500);
                while (!_serverHandledReconnection && (DateTime.UtcNow - waitStartTime) < timeout)
                {
                    await Task.Delay(50); // Check every 50ms
                }
                
                if (_serverHandledReconnection)
                {
                    var waitDuration = (DateTime.UtcNow - waitStartTime).TotalMilliseconds;
                    Console.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Server already handled reconnection (detected after {waitDuration:F0}ms), skipping JoinGame call");
                }
                else
                {
                    Console.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Server did not handle reconnection, calling JoinGame...");
                    // Server didn't handle reconnection, proceed with JoinGame
                    await JoinGameAsync(CurrentGameRoom.Code, CurrentPlayer.Name);
                }
                
                // Clear the stored state immediately (no delay)
                await ClearGameStateFromStorage();
                
                var totalDuration = (DateTime.UtcNow - handleStartTime).TotalMilliseconds;
                Console.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Reconnection handling completed in {totalDuration:F0}ms");
            }
            else
            {
                Console.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] No valid game state found for reconnection");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[{DateTime.UtcNow:HH:mm:ss.fff}] Error during reconnection: {ex.Message}");
        }
    }

    /// <summary>
    /// Manually attempts to reconnect to the SignalR hub.
    /// This is faster than waiting for automatic reconnect.
    /// </summary>
    public async Task TryReconnectAsync()
    {
        if (_hubConnection == null)
        {
            Console.WriteLine("Hub connection is null, cannot reconnect");
            return;
        }

        if (_hubConnection.State == HubConnectionState.Connected)
        {
            Console.WriteLine("Already connected, no need to reconnect");
            return;
        }

        try
        {
            Console.WriteLine($"Attempting manual reconnect. Current state: {_hubConnection.State}");
            _isReconnecting = true;
            ConnectionStateChanged?.Invoke(false);

            // Stop the connection if it's in a bad state
            if (_hubConnection.State != HubConnectionState.Disconnected)
            {
                await _hubConnection.StopAsync();
                // No delay - restart immediately for faster reconnection
            }

            // Start the connection
            var connectStartTime = DateTime.UtcNow;
            Console.WriteLine($"[{connectStartTime:HH:mm:ss.fff}] Starting connection...");
            await _hubConnection.StartAsync();
            var connectEndTime = DateTime.UtcNow;
            var connectDuration = (connectEndTime - connectStartTime).TotalMilliseconds;
            Console.WriteLine($"[{connectEndTime:HH:mm:ss.fff}] Connection established in {connectDuration:F0}ms");
            
            Console.WriteLine("Manual reconnect successful!");
            _isReconnecting = false;
            _reconnectAttempts = 0;
            ConnectionStateChanged?.Invoke(true);
            
            // Restart heartbeat timer
            StartHeartbeatTimer();
            
            // Handle reconnection (rejoin game if needed)
            await HandleReconnection();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Manual reconnect failed: {ex.Message}");
            _isReconnecting = false;
            ConnectionStateChanged?.Invoke(false);
            
            // If manual reconnect fails, let automatic reconnect handle it
            // But trigger it faster by stopping and restarting
            try
            {
                if (_hubConnection.State != HubConnectionState.Disconnected)
                {
                    await _hubConnection.StopAsync();
                }
            }
            catch
            {
                // Ignore errors when stopping
            }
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
        // Stop timers before disposing
        StopAutoStartTimer();
        StopHeartbeatTimer();
        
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