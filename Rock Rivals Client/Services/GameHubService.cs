using Microsoft.AspNetCore.SignalR.Client;
using Rock_Rivals_Client.Models;
using System.Text.Json;
using System;

namespace Rock_Rivals_Client.Services;

public class GameHubService : IAsyncDisposable
{
    private HubConnection? _hubConnection;
    private readonly string _hubUrl = "https://localhost:7298/gamehub"; // Backend URL

    // Events
    public event Action<GameRoom>? GameCreated;
    public event Action<Player>? PlayerJoined;
    public event Action<string>? PlayerLeft;
    public event Action<string>? PlayerDisconnected;
    public event Action<List<Category>>? CategoriesSelected;
    public event Action<GameRoom>? GameStarted;
    public event Action<string, int, bool, string>? TurnStarted;
    public event Action<Question>? QuestionSelected;
    public event Action<string, string, bool, string>? PlayerAnswered;
    public event Action<object>? QuestionEnded;
    public event Action<string>? Error;
    public event Action<Player>? GameJoined;
    public event Action<string, string, int>? NextPlayerTurn;
    public event Action<object>? TurnReorganized;
    public event Action? GameLeft;
    public event Action<Question, string, int>? QuestionRepeated;

    public bool IsConnected => _hubConnection?.State == HubConnectionState.Connected;
    
    public Player? CurrentPlayer { get; private set; }
    public GameRoom? CurrentGameRoom { get; private set; }

    public async Task StartAsync()
    {
        _hubConnection = new HubConnectionBuilder()
            .WithUrl(_hubUrl)
            .WithAutomaticReconnect()
            .Build();

        // Add connection state change handler for debugging
        _hubConnection.Closed += async (error) =>
        {
            Console.WriteLine($"Connection closed: {error?.Message}");
        };

        _hubConnection.Reconnecting += error =>
        {
            Console.WriteLine($"Connection reconnecting: {error?.Message}");
            return Task.CompletedTask;
        };

        _hubConnection.Reconnected += connectionId =>
        {
            Console.WriteLine($"Connection reconnected: {connectionId}");
            return Task.CompletedTask;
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
                GameCreated?.Invoke(gameData.GameRoom);
            }
                Console.WriteLine($"GameCreated: {JsonSerializer.Serialize(gameData)}");
            }
            catch(Exception ex)
            {
                Console.WriteLine($"Error deserializing GameCreated data: {ex.Message}");
                Console.WriteLine($"Raw data: {JsonSerializer.Serialize(data)}");
                Error?.Invoke($"Failed to process game creation: {ex.Message}");
            }
            
        });

        _hubConnection.On<Player>("PlayerJoined", (player) =>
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
        });

        _hubConnection.On<object>("GameJoined", (data) =>
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var gameData = JsonSerializer.Deserialize<GameJoinedData>(JsonSerializer.Serialize(data), options);
            if (gameData != null)
            {
                CurrentPlayer = gameData.Player;
                CurrentGameRoom = gameData.GameRoom;
                GameJoined?.Invoke(gameData.Player);
            }
        });

        _hubConnection.On<List<Category>>("CategoriesSelected", (categories) =>
        {
            CategoriesSelected?.Invoke(categories);
        });

        _hubConnection.On<object>("GameStarted", (data) =>
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var json = JsonSerializer.Serialize(data);
            var jsonDoc = JsonDocument.Parse(json);
            var gameRoomJson = jsonDoc.RootElement.GetProperty("gameRoom").GetRawText();
            var gameRoom = JsonSerializer.Deserialize<GameRoom>(gameRoomJson, options);
            if (gameRoom != null)
            {
                CurrentGameRoom = gameRoom;
                GameStarted?.Invoke(gameRoom);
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

        _hubConnection.On<object>("QuestionEnded", (results) =>
        {
            QuestionEnded?.Invoke(results);
        });

        _hubConnection.On<string>("PlayerLeft", (playerId) =>
        {
            if (CurrentGameRoom != null)
            {
                CurrentGameRoom.Players.RemoveAll(p => p.Id == playerId);
            }
            PlayerLeft?.Invoke(playerId);
        });

        _hubConnection.On<string>("PlayerDisconnected", (playerId) =>
        {
            if (CurrentGameRoom != null)
            {
                var player = CurrentGameRoom.Players.FirstOrDefault(p => p.Id == playerId);
                if (player != null)
                {
                    player.Status = PlayerStatus.Disconnected;
                }
            }
            PlayerDisconnected?.Invoke(playerId);
        });

        _hubConnection.On<string>("Error", (message) =>
        {
            Error?.Invoke(message);
        });

        _hubConnection.On<string>("GameLeft", (message) =>
        {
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

    public async Task CreateGameAsync(string creatorName, string gameName = "")
    {
        if (_hubConnection is not null)
        {
            await _hubConnection.SendAsync("CreateGame", creatorName, gameName);
        }
    }

    public async Task CreateGameWithCategoriesAsync(string creatorName, int[] categoryIds, string gameName = "")
    {
        if (_hubConnection is not null)
        {
            await _hubConnection.SendAsync("CreateGameWithCategories", creatorName, categoryIds, gameName);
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
        CurrentPlayer = null;
        CurrentGameRoom = null;
    }

    public async Task NotifyPlayerTimeoutAsync(string gameCode)
    {
        if (_hubConnection is not null)
        {
            await _hubConnection.SendAsync("NotifyPlayerTimeout", gameCode);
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
    }
} 