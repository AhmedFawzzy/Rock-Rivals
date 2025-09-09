using Rock_Rivals_BackEnd.Models.Game;
using System.Collections.Concurrent;

namespace Rock_Rivals_BackEnd.Data;

public class InMemoryStorage
{
    private static readonly ConcurrentDictionary<string, GameRoom> _gameRooms = new();
    private static readonly ConcurrentDictionary<string, Player> _players = new();
    private static readonly ConcurrentDictionary<string, SyncStatus> _syncStatus = new();
    private static readonly object _lockObject = new();

    // Game Room Management
    public void AddGameRoom(GameRoom room)
    {
        _gameRooms.TryAdd(room.Code, room);
        // Reset sync status for new game room
        ResetSyncStatus(room.Code);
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

    public void CleanupInactiveStaticRooms(TimeSpan inactiveAfter)
    {
        var cutoffTime = DateTime.UtcNow - inactiveAfter;
        var inactiveRooms = _gameRooms.Values
            .Where(room => room.IsStaticRoom && room.LastActivity < cutoffTime && room.Players.Count == 0)
            .ToList();

        foreach (var room in inactiveRooms)
        {
            RemoveGameRoom(room.Code);
            Console.WriteLine($"Removed inactive static room: {room.Code} (last activity: {room.LastActivity})");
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

    // Sync Status Management
    public SyncStatus GetSyncStatus(string gameCode)
    {
        _syncStatus.TryGetValue(gameCode, out var status);
        return status ?? new SyncStatus { GameCode = gameCode };
    }

    public void UpdateSyncStatus(string gameCode, SyncStatus status)
    {
        _syncStatus.AddOrUpdate(gameCode, status, (key, oldValue) => status);
    }

    public void MarkGameSynced(string gameCode)
    {
        var status = GetSyncStatus(gameCode);
        status.GameSynced = true;
        status.LastGameSync = DateTime.UtcNow;
        UpdateSyncStatus(gameCode, status);
    }

    public void MarkPlayersSynced(string gameCode)
    {
        var status = GetSyncStatus(gameCode);
        status.PlayersSynced = true;
        status.LastPlayersSync = DateTime.UtcNow;
        UpdateSyncStatus(gameCode, status);
    }

    public void MarkQuestionsSynced(string gameCode)
    {
        var status = GetSyncStatus(gameCode);
        status.QuestionsSynced = true;
        status.LastQuestionsSync = DateTime.UtcNow;
        UpdateSyncStatus(gameCode, status);
    }

    public void MarkGameStateSynced(string gameCode)
    {
        var status = GetSyncStatus(gameCode);
        status.GameStateSynced = true;
        status.LastGameStateSync = DateTime.UtcNow;
        UpdateSyncStatus(gameCode, status);
    }

    public void MarkPlayerAnswersSynced(string gameCode)
    {
        var status = GetSyncStatus(gameCode);
        status.PlayerAnswersSynced = true;
        status.LastPlayerAnswersSync = DateTime.UtcNow;
        UpdateSyncStatus(gameCode, status);
    }

    public void ResetSyncStatus(string gameCode)
    {
        _syncStatus.TryRemove(gameCode, out _);
    }
}

public class SyncStatus
{
    public string GameCode { get; set; } = string.Empty;
    public bool GameSynced { get; set; } = false;
    public bool PlayersSynced { get; set; } = false;
    public bool QuestionsSynced { get; set; } = false;
    public bool GameStateSynced { get; set; } = false;
    public bool PlayerAnswersSynced { get; set; } = false;
    public DateTime? LastGameSync { get; set; }
    public DateTime? LastPlayersSync { get; set; }
    public DateTime? LastQuestionsSync { get; set; }
    public DateTime? LastGameStateSync { get; set; }
    public DateTime? LastPlayerAnswersSync { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
} 