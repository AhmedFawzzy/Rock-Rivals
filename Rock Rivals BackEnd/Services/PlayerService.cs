using Rock_Rivals_BackEnd.Data;
using Rock_Rivals_BackEnd.Enums;
using Rock_Rivals_BackEnd.Models.Game;
using Rock_Rivals_BackEnd.Services.Interfaces;

namespace Rock_Rivals_BackEnd.Services;

public class PlayerService : IPlayerService
{
    private readonly InMemoryStorage _storage;

    public PlayerService(InMemoryStorage storage)
    {
        _storage = storage;
    }

    public async Task<Player> CreatePlayerAsync(string name, string gameCode, bool isCreator)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        var joinOrder = gameRoom?.Players.Count ?? 0;

        var player = new Player
        {
            Name = name,
            GameRoomId = gameCode,
            IsCreator = isCreator,
            JoinOrder = joinOrder,
            Status = PlayerStatus.Waiting
        };

        _storage.AddPlayer(player);
        return await Task.FromResult(player);
    }

    public async Task<Player?> GetPlayerAsync(string playerId)
    {
        return await Task.FromResult(_storage.GetPlayer(playerId));
    }

    public async Task<List<Player>> GetGamePlayersAsync(string gameCode)
    {
        var players = _storage.GetPlayersByGameRoom(gameCode);
        return await Task.FromResult(players.OrderBy(p => p.JoinOrder).ToList());
    }

    public async Task<bool> UpdatePlayerScoreAsync(string playerId, int points)
    {
        var player = _storage.GetPlayer(playerId);
        if (player == null) return false;

        player.Score += points;
        player.LastActivity = DateTime.UtcNow;
        _storage.UpdatePlayer(player);

        return await Task.FromResult(true);
    }

    public async Task<bool> SetPlayerConnectionAsync(string playerId, string connectionId)
    {
        var player = _storage.GetPlayer(playerId);
        if (player == null) return false;

        player.ConnectionId = connectionId;
        player.LastActivity = DateTime.UtcNow;
        _storage.UpdatePlayer(player);

        return await Task.FromResult(true);
    }

    public async Task<bool> UpdatePlayerStatusAsync(string playerId, PlayerStatus status)
    {
        var player = _storage.GetPlayer(playerId);
        if (player == null) return false;

        player.Status = status;
        player.LastActivity = DateTime.UtcNow;
        _storage.UpdatePlayer(player);

        return await Task.FromResult(true);
    }
} 