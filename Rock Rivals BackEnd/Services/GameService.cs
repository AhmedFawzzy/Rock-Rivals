using Rock_Rivals_BackEnd.Data;
using Rock_Rivals_BackEnd.Enums;
using Rock_Rivals_BackEnd.Models.Game;
using Rock_Rivals_BackEnd.Services.Interfaces;

namespace Rock_Rivals_BackEnd.Services;

public class GameService : IGameService
{
    private readonly InMemoryStorage _storage;
    private readonly IPlayerService _playerService;

    public GameService(InMemoryStorage storage, IPlayerService playerService)
    {
        _storage = storage;
        _playerService = playerService;
    }

    public async Task<GameRoom> CreateGameAsync(string creatorName, string gameName = "")
    {
        var gameCode = GenerateUniqueGameCode();
        var gameRoom = new GameRoom
        {
            Code = gameCode,
            Name = string.IsNullOrWhiteSpace(gameName) ? $"Rock Rivals Game {gameCode}" : gameName.Trim(),
            Status = GameStatus.Waiting,
            CreatedAt = DateTime.UtcNow
        };

        // Create the creator player
        var creator = await _playerService.CreatePlayerAsync(creatorName, gameCode, true);
        gameRoom.CreatorId = creator.Id;
        gameRoom.Players.Add(creator);

        _storage.AddGameRoom(gameRoom);
        return gameRoom;
    }

    public async Task<GameRoom> CreateGameWithCategoriesAsync(string creatorName, int[] categoryIds, string gameName = "")
    {
        // Validate category selection (3-6 categories)
        if (categoryIds.Length < 3 || categoryIds.Length > 6)
        {
            throw new ArgumentException("Must select between 3 and 6 categories");
        }

        var gameCode = GenerateUniqueGameCode();
        var gameRoom = new GameRoom
        {
            Code = gameCode,
            Name = string.IsNullOrWhiteSpace(gameName) ? $"Rock Rivals Game {gameCode}" : gameName.Trim(),
            Status = GameStatus.Waiting,
            CreatedAt = DateTime.UtcNow,
            SelectedCategories = categoryIds.ToList()
        };

        // Create the creator player
        var creator = await _playerService.CreatePlayerAsync(creatorName, gameCode, true);
        gameRoom.CreatorId = creator.Id;
        gameRoom.Players.Add(creator);

        _storage.AddGameRoom(gameRoom);
        return gameRoom;
    }

    public async Task<GameRoom?> JoinGameAsync(string gameCode, string playerName)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null) return null;

        // Check if game is accepting players
        if (gameRoom.Status != GameStatus.Waiting) return null;

        // Check if game is full (max 4 players)
        if (gameRoom.Players.Count >= 4) return null;

        // Create new player
        var player = await _playerService.CreatePlayerAsync(playerName, gameCode, false);
        gameRoom.Players.Add(player);

        _storage.UpdateGameRoom(gameRoom);
        return gameRoom;
    }

    public async Task<bool> SelectCategoriesAsync(string gameCode, int[] categoryIds)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null) return false;

        // Validate category selection (3-6 categories)
        if (categoryIds.Length < 3 || categoryIds.Length > 6) return false;

        gameRoom.SelectedCategories = categoryIds.ToList();
        _storage.UpdateGameRoom(gameRoom);

        return await Task.FromResult(true);
    }

    public async Task<bool> StartGameAsync(string gameCode)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null) return false;

        // Validate game can start
        if (gameRoom.Status != GameStatus.Waiting) return false;
        if (gameRoom.Players.Count < 2) return false;
        if (gameRoom.SelectedCategories.Count < 3) return false;

        // Start the game
        gameRoom.Status = GameStatus.InProgress;
        gameRoom.CurrentTurn = 0;
        gameRoom.GameState.CurrentPlayerId = gameRoom.Players[0].Id;
        gameRoom.GameState.TurnStartTime = DateTime.UtcNow;
        gameRoom.GameState.CurrentPhase = TurnPhase.SelectingQuestion;

        _storage.UpdateGameRoom(gameRoom);
        return await Task.FromResult(true);
    }

    public async Task<GameRoom?> GetGameStatusAsync(string gameCode)
    {
        return await Task.FromResult(_storage.GetGameRoom(gameCode));
    }

    public async Task<bool> LeaveGameAsync(string gameCode, string playerId)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null) return false;

        var player = gameRoom.Players.FirstOrDefault(p => p.Id == playerId);
        if (player == null) return false;

        gameRoom.Players.Remove(player);
        _storage.RemovePlayer(playerId);

        // If creator left, assign new creator
        if (gameRoom.CreatorId == playerId && gameRoom.Players.Count > 0)
        {
            var newCreator = gameRoom.Players.First();
            newCreator.IsCreator = true;
            gameRoom.CreatorId = newCreator.Id;
        }

        // If no players left, remove game
        if (gameRoom.Players.Count == 0)
        {
            _storage.RemoveGameRoom(gameCode);
        }
        else
        {
            _storage.UpdateGameRoom(gameRoom);
        }

        return await Task.FromResult(true);
    }

    public string GenerateUniqueGameCode()
    {
        string code;
        do
        {
            code = GenerateRandomCode();
        } while (_storage.GameRoomExists(code));

        return code;
    }

    private static string GenerateRandomCode()
    {
        const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        var random = new Random();
        return new string(Enumerable.Repeat(chars, 6)
            .Select(s => s[random.Next(s.Length)]).ToArray());
    }

    public async Task<Player?> GetCurrentPlayerAsync(string gameCode)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null) return null;

        return await Task.FromResult(
            gameRoom.Players.FirstOrDefault(p => p.Id == gameRoom.GameState.CurrentPlayerId)
        );
    }

    public async Task<bool> AdvanceTurnAsync(string gameCode)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null) return false;

        var currentPlayerIndex = gameRoom.Players.FindIndex(p => p.Id == gameRoom.GameState.CurrentPlayerId);
        var nextPlayerIndex = (currentPlayerIndex + 1) % gameRoom.Players.Count;

        gameRoom.GameState.CurrentPlayerId = gameRoom.Players[nextPlayerIndex].Id;
        gameRoom.GameState.TurnStartTime = DateTime.UtcNow;
        gameRoom.GameState.CurrentPhase = TurnPhase.SelectingQuestion;
        gameRoom.CurrentTurn++;

        _storage.UpdateGameRoom(gameRoom);
        return await Task.FromResult(true);
    }

    public async Task<bool> IsPlayerTurnAsync(string gameCode, string playerId)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null) return false;

        return await Task.FromResult(gameRoom.GameState.CurrentPlayerId == playerId);
    }
} 