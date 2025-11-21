using Rock_Rivals_BackEnd.Data;
using Rock_Rivals_BackEnd.Enums;
using Rock_Rivals_BackEnd.Models.Game;
using Rock_Rivals_BackEnd.Models.Identity;
using Rock_Rivals_BackEnd.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using System.Diagnostics;

namespace Rock_Rivals_BackEnd.Services;

public class PlayerService : IPlayerService
{
    private readonly InMemoryStorage _storage;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IApplicationLogger? _appLogger;

    public PlayerService(InMemoryStorage storage, UserManager<ApplicationUser> userManager, IApplicationLogger? appLogger = null)
    {
        _storage = storage;
        _userManager = userManager;
        _appLogger = appLogger;
    }

    public async Task<Player> CreatePlayerAsync(string name, string gameCode, bool isCreator, string? userId = null)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("PlayerService", nameof(PlayerService), nameof(CreatePlayerAsync), new Dictionary<string, object?>
            {
                ["name"] = name,
                ["gameCode"] = gameCode,
                ["isCreator"] = isCreator,
                ["userId"] = userId
            }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        Player? result = null;
        Exception? exception = null;

        try
        {
            var gameRoom = _storage.GetGameRoom(gameCode);
            
            _appLogger?.LogBranchDecision("PlayerService", "GameRoomExists", gameRoom != null ? "Found" : "NotFound", new { gameCode }, correlationId);
            
            // Calculate join order based on existing players in the game room
            // Get the maximum join order and add 1, or start at 0 if no players
            int joinOrder = 0;
            if (gameRoom != null && gameRoom.Players != null && gameRoom.Players.Count > 0)
            {
                // Get the maximum join order from existing players and add 1
                joinOrder = gameRoom.Players.Max(p => p.JoinOrder) + 1;
                _appLogger?.LogInformation("PlayerService", $"Calculated join order: {joinOrder} for game {gameCode}", new Dictionary<string, object?> { ["joinOrder"] = joinOrder, ["existingPlayers"] = gameRoom.Players.Count }, correlationId);
            }

            // Use the authenticated user's ID if provided, otherwise generate a temporary ID
            var playerId = userId ?? Guid.NewGuid().ToString();
            _appLogger?.LogBranchDecision("PlayerService", "PlayerIdSource", userId != null ? "FromUserId" : "Generated", new { playerId }, correlationId);

            var player = new Player
            {
                Id = playerId,
                Name = name,
                GameRoomId = gameCode,
                IsCreator = isCreator,
                JoinOrder = joinOrder,
                Status = PlayerStatus.Waiting,
                UserId = userId
            };

            _storage.AddPlayer(player);
            
            _appLogger?.LogStateChange("PlayerService", "PlayerCreated", null, new { playerId, name, gameCode, isCreator, joinOrder, status = player.Status }, correlationId);
            
            result = player;
            stopwatch.Stop();
            
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("PlayerService", nameof(PlayerService), nameof(CreatePlayerAsync), result, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return await Task.FromResult(result);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            exception = ex;
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("PlayerService", $"Exception in {nameof(CreatePlayerAsync)}", ex, new Dictionary<string, object?> { ["name"] = name, ["gameCode"] = gameCode }, correlationId);
            }
            throw;
        }
    }

    public async Task<Player?> GetPlayerAsync(string playerId)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("PlayerService", nameof(PlayerService), nameof(GetPlayerAsync), new Dictionary<string, object?> { ["playerId"] = playerId }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var result = _storage.GetPlayer(playerId);
            stopwatch.Stop();
            
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("PlayerService", nameof(PlayerService), nameof(GetPlayerAsync), result, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }
            
            return await Task.FromResult(result);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("PlayerService", $"Exception in {nameof(GetPlayerAsync)}", ex, new Dictionary<string, object?> { ["playerId"] = playerId }, correlationId);
            }
            throw;
        }
    }

    public async Task<List<Player>> GetGamePlayersAsync(string gameCode)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("PlayerService", nameof(PlayerService), nameof(GetGamePlayersAsync), new Dictionary<string, object?> { ["gameCode"] = gameCode }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var players = _storage.GetPlayersByGameRoom(gameCode);
            var result = players.OrderBy(p => p.JoinOrder).ToList();
            stopwatch.Stop();
            
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("PlayerService", nameof(PlayerService), nameof(GetGamePlayersAsync), new { count = result.Count }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }
            
            return await Task.FromResult(result);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("PlayerService", $"Exception in {nameof(GetGamePlayersAsync)}", ex, new Dictionary<string, object?> { ["gameCode"] = gameCode }, correlationId);
            }
            throw;
        }
    }

    public async Task<bool> UpdatePlayerScoreAsync(string playerId, int points)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("PlayerService", nameof(PlayerService), nameof(UpdatePlayerScoreAsync), new Dictionary<string, object?> { ["playerId"] = playerId, ["points"] = points }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var player = _storage.GetPlayer(playerId);
            if (player == null)
            {
                _appLogger?.LogBranchDecision("PlayerService", "PlayerExists", "NotFound", new { playerId }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("PlayerService", nameof(PlayerService), nameof(UpdatePlayerScoreAsync), false, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return false;
            }

            var oldScore = player.Score;
            player.Score += points;
            player.LastActivity = DateTime.UtcNow;
            _storage.UpdatePlayer(player);

            _appLogger?.LogStateChange("PlayerService", "PlayerScoreUpdated", new { oldScore }, new { newScore = player.Score, pointsAdded = points }, correlationId);

            // Also update the player in the game room
            var gameRoom = _storage.GetGameRoom(player.GameRoomId);
            if (gameRoom != null)
            {
                var gameRoomPlayer = gameRoom.Players.FirstOrDefault(p => p.Id == playerId);
                if (gameRoomPlayer != null)
                {
                    gameRoomPlayer.Score = player.Score;
                    gameRoomPlayer.LastActivity = player.LastActivity;
                    _storage.UpdateGameRoom(gameRoom);
                    _appLogger?.LogInformation("PlayerService", $"Updated player {player.Name} score in game room. New score: {player.Score}", new Dictionary<string, object?> { ["playerName"] = player.Name, ["score"] = player.Score }, correlationId);
                }
                else
                {
                    _appLogger?.LogWarning("PlayerService", $"Player {player.Name} not found in game room players list", new Dictionary<string, object?> { ["playerName"] = player.Name, ["gameCode"] = player.GameRoomId }, correlationId);
                }
            }
            else
            {
                _appLogger?.LogWarning("PlayerService", $"Game room {player.GameRoomId} not found when updating player score", new Dictionary<string, object?> { ["gameCode"] = player.GameRoomId }, correlationId);
            }

            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("PlayerService", nameof(PlayerService), nameof(UpdatePlayerScoreAsync), true, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return await Task.FromResult(true);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("PlayerService", $"Exception in {nameof(UpdatePlayerScoreAsync)}", ex, new Dictionary<string, object?> { ["playerId"] = playerId, ["points"] = points }, correlationId);
            }
            throw;
        }
    }

    public async Task<bool> SetPlayerConnectionAsync(string playerId, string connectionId)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("PlayerService", nameof(PlayerService), nameof(SetPlayerConnectionAsync), new Dictionary<string, object?> { ["playerId"] = playerId, ["connectionId"] = connectionId }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var player = _storage.GetPlayer(playerId);
            if (player == null)
            {
                _appLogger?.LogBranchDecision("PlayerService", "PlayerExists", "NotFound", new { playerId }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("PlayerService", nameof(PlayerService), nameof(SetPlayerConnectionAsync), false, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return false;
            }

            var oldConnectionId = player.ConnectionId;
            player.ConnectionId = connectionId;
            player.LastActivity = DateTime.UtcNow;
            _storage.UpdatePlayer(player);

            _appLogger?.LogStateChange("PlayerService", "PlayerConnectionUpdated", new { oldConnectionId }, new { newConnectionId = connectionId }, correlationId);

            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("PlayerService", nameof(PlayerService), nameof(SetPlayerConnectionAsync), true, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return await Task.FromResult(true);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("PlayerService", $"Exception in {nameof(SetPlayerConnectionAsync)}", ex, new Dictionary<string, object?> { ["playerId"] = playerId, ["connectionId"] = connectionId }, correlationId);
            }
            throw;
        }
    }

    public async Task<bool> UpdatePlayerStatusAsync(string playerId, PlayerStatus status)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("PlayerService", nameof(PlayerService), nameof(UpdatePlayerStatusAsync), new Dictionary<string, object?> { ["playerId"] = playerId, ["status"] = status.ToString() }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var player = _storage.GetPlayer(playerId);
            if (player == null)
            {
                _appLogger?.LogBranchDecision("PlayerService", "PlayerExists", "NotFound", new { playerId }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("PlayerService", nameof(PlayerService), nameof(UpdatePlayerStatusAsync), false, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return false;
            }

            var oldStatus = player.Status;
            player.Status = status;
            player.LastActivity = DateTime.UtcNow;
            _storage.UpdatePlayer(player);

            _appLogger?.LogStateChange("PlayerService", "PlayerStatusUpdated", new { oldStatus = oldStatus.ToString() }, new { newStatus = status.ToString() }, correlationId);

            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("PlayerService", nameof(PlayerService), nameof(UpdatePlayerStatusAsync), true, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return await Task.FromResult(true);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("PlayerService", $"Exception in {nameof(UpdatePlayerStatusAsync)}", ex, new Dictionary<string, object?> { ["playerId"] = playerId, ["status"] = status.ToString() }, correlationId);
            }
            throw;
        }
    }


} 