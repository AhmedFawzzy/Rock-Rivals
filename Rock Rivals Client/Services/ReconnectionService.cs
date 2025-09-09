using Rock_Rivals_Client.Models;
using System.Text.Json;

namespace Rock_Rivals_Client.Services;

public class ReconnectionService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<ReconnectionService> _logger;

    public ReconnectionService(HttpClient httpClient, ILogger<ReconnectionService> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<ActiveGameInfo?> CheckForActiveGameAsync(string playerId)
    {
        try
        {
            _logger.LogInformation($"Checking for active game for player: {playerId}");
            
            var response = await _httpClient.GetAsync($"api/player/check-active-game/{playerId}");
            
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<ActiveGameResponse>(jsonContent, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (result?.HasActiveGame == true)
                {
                    _logger.LogInformation($"Found active game for player {playerId}: {result.GameCode}");
                    return new ActiveGameInfo
                    {
                        GameId = result.GameId,
                        GameCode = result.GameCode,
                        GameTitle = result.GameTitle,
                        GameStatus = result.GameStatus,
                        IsActive = result.IsActive,
                        IsCompleted = result.IsCompleted,
                        StartedAt = result.StartedAt,
                        CompletedAt = result.CompletedAt,
                        Player = new PlayerInfo
                        {
                            PlayerRecordId = result.Player.PlayerRecordId,
                            PlayerId = result.Player.PlayerId,
                            PlayerName = result.Player.PlayerName,
                            JoinOrder = result.Player.JoinOrder,
                            PlayerStatus = result.Player.PlayerStatus,
                            Points = result.Player.Points,
                            QuestionsAnswered = result.Player.QuestionsAnswered,
                            CorrectAnswers = result.Player.CorrectAnswers,
                            IsCurrentTurn = result.Player.IsCurrentTurn,
                            JoinedDate = result.Player.JoinedDate,
                            LeftDate = result.Player.LeftDate
                        }
                    };
                }
                else
                {
                    _logger.LogInformation($"No active game found for player {playerId}");
                    return null;
                }
            }
            else
            {
                _logger.LogWarning($"Failed to check active game for player {playerId}. Status: {response.StatusCode}");
                return null;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error checking active game for player {playerId}");
            return null;
        }
    }

    public async Task<ReconnectInfo?> GetReconnectInfoAsync(string playerId)
    {
        try
        {
            _logger.LogInformation($"Getting reconnect info for player: {playerId}");
            
            var response = await _httpClient.GetAsync($"api/player/reconnect/{playerId}");
            
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<ReconnectResponse>(jsonContent, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (result?.CanReconnect == true)
                {
                    _logger.LogInformation($"Player {playerId} can reconnect to game {result.GameCode}");
                    return new ReconnectInfo
                    {
                        CanReconnect = result.CanReconnect,
                        GameId = result.GameId,
                        GameCode = result.GameCode,
                        GameTitle = result.GameTitle,
                        GameStatus = result.GameStatus,
                        Player = new PlayerReconnectInfo
                        {
                            PlayerId = result.Player.PlayerId,
                            PlayerName = result.Player.PlayerName,
                            Points = result.Player.Points,
                            IsCurrentTurn = result.Player.IsCurrentTurn
                        },
                        Message = result.Message
                    };
                }
                else
                {
                    _logger.LogInformation($"Player {playerId} cannot reconnect: {result?.Message}");
                    return null;
                }
            }
            else
            {
                _logger.LogWarning($"Failed to get reconnect info for player {playerId}. Status: {response.StatusCode}");
                return null;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error getting reconnect info for player {playerId}");
            return null;
        }
    }

    public async Task<ActiveGameInfo?> CheckForCurrentUserActiveGameAsync()
    {
        try
        {
            _logger.LogInformation("Checking for active game for current authenticated user");
            
            var response = await _httpClient.GetAsync("api/player/check-current-user-active-game");
            
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<ActiveGameResponse>(jsonContent, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (result?.HasActiveGame == true)
                {
                    _logger.LogInformation($"Found active game for current user: {result.GameCode}");
                    return new ActiveGameInfo
                    {
                        GameId = result.GameId,
                        GameCode = result.GameCode,
                        GameTitle = result.GameTitle,
                        GameStatus = result.GameStatus,
                        IsActive = result.IsActive,
                        IsCompleted = result.IsCompleted,
                        StartedAt = result.StartedAt,
                        CompletedAt = result.CompletedAt,
                        Player = new PlayerInfo
                        {
                            PlayerRecordId = result.Player.PlayerRecordId,
                            PlayerId = result.Player.PlayerId,
                            PlayerName = result.Player.PlayerName,
                            JoinOrder = result.Player.JoinOrder,
                            PlayerStatus = result.Player.PlayerStatus,
                            Points = result.Player.Points,
                            QuestionsAnswered = result.Player.QuestionsAnswered,
                            CorrectAnswers = result.Player.CorrectAnswers,
                            IsCurrentTurn = result.Player.IsCurrentTurn,
                            JoinedDate = result.Player.JoinedDate,
                            LeftDate = result.Player.LeftDate
                        }
                    };
                }
                else
                {
                    _logger.LogInformation("No active game found for current user");
                    return null;
                }
            }
            else
            {
                _logger.LogWarning($"Failed to check active game for current user. Status: {response.StatusCode}");
                return null;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking active game for current user");
            return null;
        }
    }

    public async Task<ReconnectInfo?> GetCurrentUserReconnectInfoAsync()
    {
        try
        {
            _logger.LogInformation("Getting reconnect info for current authenticated user");
            
            var response = await _httpClient.GetAsync("api/player/reconnect-current-user");
            
            if (response.IsSuccessStatusCode)
            {
                var jsonContent = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<ReconnectResponse>(jsonContent, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (result?.CanReconnect == true)
                {
                    _logger.LogInformation($"Current user can reconnect to game {result.GameCode}");
                    return new ReconnectInfo
                    {
                        CanReconnect = result.CanReconnect,
                        GameId = result.GameId,
                        GameCode = result.GameCode,
                        GameTitle = result.GameTitle,
                        GameStatus = result.GameStatus,
                        Player = new PlayerReconnectInfo
                        {
                            PlayerId = result.Player.PlayerId,
                            PlayerName = result.Player.PlayerName,
                            Points = result.Player.Points,
                            IsCurrentTurn = result.Player.IsCurrentTurn
                        },
                        Message = result.Message
                    };
                }
                else
                {
                    _logger.LogInformation($"Current user cannot reconnect: {result?.Message}");
                    return null;
                }
            }
            else
            {
                _logger.LogWarning($"Failed to get reconnect info for current user. Status: {response.StatusCode}");
                return null;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting reconnect info for current user");
            return null;
        }
    }
}

// Response models
public class ActiveGameResponse
{
    public bool HasActiveGame { get; set; }
    public int GameId { get; set; }
    public string GameCode { get; set; } = string.Empty;
    public string GameTitle { get; set; } = string.Empty;
    public int GameStatus { get; set; }
    public bool IsActive { get; set; }
    public bool IsCompleted { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public PlayerResponse Player { get; set; } = new();
    public string Message { get; set; } = string.Empty;
}

public class PlayerResponse
{
    public int PlayerRecordId { get; set; }
    public string PlayerId { get; set; } = string.Empty;
    public string PlayerName { get; set; } = string.Empty;
    public int JoinOrder { get; set; }
    public int PlayerStatus { get; set; }
    public int Points { get; set; }
    public int QuestionsAnswered { get; set; }
    public int CorrectAnswers { get; set; }
    public bool IsCurrentTurn { get; set; }
    public DateTime? JoinedDate { get; set; }
    public DateTime? LeftDate { get; set; }
}

public class ReconnectResponse
{
    public bool CanReconnect { get; set; }
    public int GameId { get; set; }
    public string GameCode { get; set; } = string.Empty;
    public string GameTitle { get; set; } = string.Empty;
    public int GameStatus { get; set; }
    public PlayerReconnectResponse Player { get; set; } = new();
    public string Message { get; set; } = string.Empty;
}

public class PlayerReconnectResponse
{
    public string PlayerId { get; set; } = string.Empty;
    public string PlayerName { get; set; } = string.Empty;
    public int Points { get; set; }
    public bool IsCurrentTurn { get; set; }
}

// Data models
public class ActiveGameInfo
{
    public int GameId { get; set; }
    public string GameCode { get; set; } = string.Empty;
    public string GameTitle { get; set; } = string.Empty;
    public int GameStatus { get; set; }
    public bool IsActive { get; set; }
    public bool IsCompleted { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public PlayerInfo Player { get; set; } = new();
}

public class PlayerInfo
{
    public int PlayerRecordId { get; set; }
    public string PlayerId { get; set; } = string.Empty;
    public string PlayerName { get; set; } = string.Empty;
    public int JoinOrder { get; set; }
    public int PlayerStatus { get; set; }
    public int Points { get; set; }
    public int QuestionsAnswered { get; set; }
    public int CorrectAnswers { get; set; }
    public bool IsCurrentTurn { get; set; }
    public DateTime? JoinedDate { get; set; }
    public DateTime? LeftDate { get; set; }
}

public class ReconnectInfo
{
    public bool CanReconnect { get; set; }
    public int GameId { get; set; }
    public string GameCode { get; set; } = string.Empty;
    public string GameTitle { get; set; } = string.Empty;
    public int GameStatus { get; set; }
    public PlayerReconnectInfo Player { get; set; } = new();
    public string Message { get; set; } = string.Empty;
}

public class PlayerReconnectInfo
{
    public string PlayerId { get; set; } = string.Empty;
    public string PlayerName { get; set; } = string.Empty;
    public int Points { get; set; }
    public bool IsCurrentTurn { get; set; }
}
