using Rock_Rivals_BackEnd.Data;
using Rock_Rivals_BackEnd.Enums;
using Rock_Rivals_BackEnd.Models.Game;
using Rock_Rivals_BackEnd.Models.Identity;
using Rock_Rivals_BackEnd.Services.Interfaces;
using Microsoft.AspNetCore.Identity;

namespace Rock_Rivals_BackEnd.Services;

public class PlayerService : IPlayerService
{
    private readonly InMemoryStorage _storage;
    private readonly UserManager<ApplicationUser> _userManager;

    public PlayerService(InMemoryStorage storage, UserManager<ApplicationUser> userManager)
    {
        _storage = storage;
        _userManager = userManager;
    }

    public async Task<Player> CreatePlayerAsync(string name, string gameCode, bool isCreator, string? userId = null)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        
        // Calculate join order based on existing players in the game room
        // Get the maximum join order and add 1, or start at 0 if no players
        int joinOrder = 0;
        if (gameRoom != null && gameRoom.Players != null && gameRoom.Players.Count > 0)
        {
            // Get the maximum join order from existing players and add 1
            joinOrder = gameRoom.Players.Max(p => p.JoinOrder) + 1;
        }

        // Use the authenticated user's ID if provided, otherwise generate a temporary ID
        var playerId = userId ?? Guid.NewGuid().ToString();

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
                Console.WriteLine($"Updated player {player.Name} score in game room. New score: {player.Score}");
            }
            else
            {
                Console.WriteLine($"Warning: Player {player.Name} not found in game room players list");
            }
        }
        else
        {
            Console.WriteLine($"Warning: Game room {player.GameRoomId} not found when updating player score");
        }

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