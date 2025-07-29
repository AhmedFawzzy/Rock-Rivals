using Rock_Rivals_BackEnd.Models.Game;
using System.Collections.Concurrent;

namespace Rock_Rivals_BackEnd.Data;

public class InMemoryStorage
{
    private static readonly ConcurrentDictionary<string, GameRoom> _gameRooms = new();
    private static readonly ConcurrentDictionary<string, Player> _players = new();
    private static readonly object _lockObject = new();

    // Game Room Management
    public void AddGameRoom(GameRoom room)
    {
        _gameRooms.TryAdd(room.Code, room);
    }

    public GameRoom? GetGameRoom(string code)
    {
        _gameRooms.TryGetValue(code, out var room);
        return room;
    }

    public void UpdateGameRoom(GameRoom room)
    {
        _gameRooms.AddOrUpdate(room.Code, room, (key, oldValue) => room);
    }

    public bool RemoveGameRoom(string code)
    {
        return _gameRooms.TryRemove(code, out _);
    }

    public List<GameRoom> GetAllGameRooms()
    {
        return _gameRooms.Values.ToList();
    }

    // Player Management
    public void AddPlayer(Player player)
    {
        _players.TryAdd(player.Id, player);
    }

    public Player? GetPlayer(string playerId)
    {
        _players.TryGetValue(playerId, out var player);
        return player;
    }

    public void UpdatePlayer(Player player)
    {
        _players.AddOrUpdate(player.Id, player, (key, oldValue) => player);
    }

    public bool RemovePlayer(string playerId)
    {
        return _players.TryRemove(playerId, out _);
    }

    public List<Player> GetPlayersByGameRoom(string gameCode)
    {
        return _players.Values.Where(p => p.GameRoomId == gameCode).ToList();
    }

    public List<Player> GetAllPlayers()
    {
        return _players.Values.ToList();
    }

    // Utility Methods
    public bool GameRoomExists(string code)
    {
        return _gameRooms.ContainsKey(code);
    }

    public bool PlayerExists(string playerId)
    {
        return _players.ContainsKey(playerId);
    }

    public Player? GetPlayerByConnectionId(string connectionId)
    {
        return _players.Values.FirstOrDefault(p => p.ConnectionId == connectionId);
    }

    public void RemovePlayerFromGameRoom(string playerId)
    {
        lock (_lockObject)
        {
            var player = GetPlayer(playerId);
            if (player != null)
            {
                var gameRoom = GetGameRoom(player.GameRoomId);
                if (gameRoom != null)
                {
                    gameRoom.Players.RemoveAll(p => p.Id == playerId);
                    UpdateGameRoom(gameRoom);
                }
                RemovePlayer(playerId);
            }
        }
    }

    // Cleanup Methods
    public void CleanupExpiredGames(TimeSpan expireAfter)
    {
        var cutoffTime = DateTime.UtcNow - expireAfter;
        var expiredRooms = _gameRooms.Values
            .Where(room => room.CreatedAt < cutoffTime)
            .ToList();

        foreach (var room in expiredRooms)
        {
            RemoveGameRoom(room.Code);
            // Remove all players from the expired room
            var playersToRemove = _players.Values
                .Where(p => p.GameRoomId == room.Code)
                .ToList();

            foreach (var player in playersToRemove)
            {
                RemovePlayer(player.Id);
            }
        }
    }

    public int GetActiveGameCount()
    {
        return _gameRooms.Count;
    }

    public int GetTotalPlayerCount()
    {
        return _players.Count;
    }
} 