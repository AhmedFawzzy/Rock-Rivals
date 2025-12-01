using Rock_Rivals_BackEnd.Data;
using Rock_Rivals_BackEnd.Enums;
using Rock_Rivals_BackEnd.Models.Game;
using Rock_Rivals_BackEnd.Services.Interfaces;
using System.Diagnostics;

namespace Rock_Rivals_BackEnd.Services;

public class GameService : IGameService
{
    private readonly InMemoryStorage _storage;
    private readonly IPlayerService _playerService;
    private readonly ICacheToDatabaseSyncService? _syncService;
    private readonly IApplicationLogger? _appLogger;
    private readonly IRockRivalsService _rockRivalsService;

    public GameService(IRockRivalsService rockRivalsService, InMemoryStorage storage, IPlayerService playerService, ICacheToDatabaseSyncService? syncService = null, IApplicationLogger? appLogger = null)
    {
        _storage = storage;
        _playerService = playerService;
        _syncService = syncService;
        _appLogger = appLogger;
        _rockRivalsService = rockRivalsService;
    }

    public async Task<GameRoom> CreateGameAsync(string creatorName, string gameName = "", int maxPlayers = 4, bool isPublic = true, string? creatorUserId = null)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("GameService", nameof(GameService), nameof(CreateGameAsync), new Dictionary<string, object?>
            {
                ["creatorName"] = creatorName,
                ["gameName"] = gameName,
                ["maxPlayers"] = maxPlayers,
                ["isPublic"] = isPublic,
                ["creatorUserId"] = creatorUserId
            }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        GameRoom? result = null;
        Exception? exception = null;

        try
        {
            // Validate max players range (2-4 players)
            if (maxPlayers < 2 || maxPlayers > 4)
            {
                _appLogger?.LogBranchDecision("GameService", "MaxPlayersValidation", "InvalidRange", new { maxPlayers }, correlationId);
                throw new ArgumentException("Max players must be between 2 and 4");
            }

            var gameCode = GenerateUniqueGameCode();
            var gameRoom = new GameRoom
            {
                Code = gameCode,
                Name = string.IsNullOrWhiteSpace(gameName) ? $"Rock Rivals Game {gameCode}" : gameName.Trim(),
                Status = GameStatus.Waiting,
                CreatedAt = DateTime.UtcNow,
                MaxPlayers = maxPlayers,
                IsPublic = isPublic,
                IsStaticRoom = true, // Make all rooms static by default
                LastActivity = DateTime.UtcNow
            };

            _appLogger?.LogStateChange("GameService", "GameCreated", null, new { gameCode, status = gameRoom.Status, maxPlayers }, correlationId);

            // Create the creator player
            var creator = await _playerService.CreatePlayerAsync(creatorName, gameCode, true, creatorUserId);
            gameRoom.CreatorId = creator.Id;
            gameRoom.Players.Add(creator);

            _storage.AddGameRoom(gameRoom);
            result = gameRoom;

            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("GameService", nameof(GameService), nameof(CreateGameAsync), result, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return result;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            exception = ex;
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("GameService", $"Exception in {nameof(CreateGameAsync)}", ex, new Dictionary<string, object?>
                {
                    ["creatorName"] = creatorName,
                    ["gameName"] = gameName,
                    ["maxPlayers"] = maxPlayers
                }, correlationId);
            }
            throw;
        }
    }

    public async Task<GameRoom> CreateGameWithCategoriesAsync(string creatorName, int[] categoryIds, string gameName = "", int maxPlayers = 4, bool isPublic = true, string? creatorUserId = null)
    {
        // Validate category selection (3-6 categories)
        if (categoryIds.Length < 3 || categoryIds.Length > 6)
        {
            throw new ArgumentException("Must select between 3 and 6 categories");
        }

        // Validate max players range (2-4 players)
        if (maxPlayers < 2 || maxPlayers > 4)
        {
            throw new ArgumentException("Max players must be between 2 and 4");
        }

        var gameCode = GenerateUniqueGameCode();
        var gameRoom = new GameRoom
        {
            Code = gameCode,
            Name = string.IsNullOrWhiteSpace(gameName) ? $"Rock Rivals Game {gameCode}" : gameName.Trim(),
            Status = GameStatus.Waiting,
            CreatedAt = DateTime.UtcNow,
            SelectedCategories = categoryIds.ToList(),
            MaxPlayers = maxPlayers,
            IsPublic = isPublic,
            IsStaticRoom = true, // Make all rooms static by default
            LastActivity = DateTime.UtcNow
        };

        // Create the creator player
        var creator = await _playerService.CreatePlayerAsync(creatorName, gameCode, true, creatorUserId);
        gameRoom.CreatorId = creator.Id;
        gameRoom.Players.Add(creator);

        _storage.AddGameRoom(gameRoom);
        return gameRoom;
    }

    public async Task<GameRoom?> JoinGameAsync(string gameCode, string playerName, string? userId = null)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null) return null;

        // Check if game is accepting players (both waiting and in-progress)
        if (gameRoom.Status != GameStatus.Waiting && gameRoom.Status != GameStatus.InProgress) return null;

        // Check if game is full
        if (gameRoom.Players.Count >= gameRoom.MaxPlayers) return null;

        // Check if game is in grace period (creator disconnected)
        if (gameRoom.GracePeriodEndTime.HasValue)
        {
            // Cancel grace period since someone is joining
            gameRoom.GracePeriodEndTime = null;
        }

        // Create new player
        var player = await _playerService.CreatePlayerAsync(playerName, gameCode, false, userId);
        
        // Set appropriate status based on game state
        if (gameRoom.Status == GameStatus.InProgress)
        {
            player.Status = PlayerStatus.Active;
        }
        
        // If this is a static room and it's empty, make the first player the admin
        if (gameRoom.IsStaticRoom && gameRoom.Players.Count == 0)
        {
            player.IsCreator = true;
            gameRoom.CreatorId = player.Id;
            Console.WriteLine($"Static room {gameCode} was empty. {playerName} becomes the new admin.");
        }
        
        gameRoom.Players.Add(player);
        gameRoom.LastActivity = DateTime.UtcNow; // Update last activity

        _storage.UpdateGameRoom(gameRoom);
        
        // Trigger sync for new player
        if (_syncService != null)
        {
            _ = Task.Run(async () => await _syncService.HandleDataChangeAsync(gameCode, "player_joined"));
        }
        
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
        
        // Ensure the creator starts first
        gameRoom.GameState.CurrentPlayerId = gameRoom.CreatorId;
        gameRoom.GameState.TurnStartTime = DateTime.UtcNow;
        gameRoom.GameState.CurrentPhase = TurnPhase.SelectingQuestion;

        _storage.UpdateGameRoom(gameRoom);
        
        // Trigger sync for game state change
        if (_syncService != null)
        {
            _ = Task.Run(async () => await _syncService.HandleDataChangeAsync(gameCode, "game_status_changed"));
        }
        
        // Log the creator information
        var creator = gameRoom.Players.FirstOrDefault(p => p.Id == gameRoom.CreatorId);
        Console.WriteLine($"Game {gameCode} started. Creator: {creator?.Name} (ID: {gameRoom.CreatorId})");
        
        return await Task.FromResult(true);
    }

    public async Task<GameRoom?> GetGameStatusAsync(string gameCode)
    {
        return await Task.FromResult(_storage.GetGameRoom(gameCode));
    }

    public Task<bool> IsGameAvailableForJoiningAsync(string gameCode)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null)
        {
                    Console.WriteLine($"IsGameAvailableForJoining: Game {gameCode} not found");
        return Task.FromResult(false);
        }

        Console.WriteLine($"IsGameAvailableForJoining: Game {gameCode} - Status: {gameRoom.Status}, Players: {gameRoom.Players.Count}/{gameRoom.MaxPlayers}, GracePeriod: {gameRoom.GracePeriodEndTime}, IsStatic: {gameRoom.IsStaticRoom}, LastActivity: {gameRoom.LastActivity}");

        // Game must be in waiting or in-progress status (allow reconnection to in-progress games)
        if (gameRoom.Status != GameStatus.Waiting && gameRoom.Status != GameStatus.InProgress)
        {
            Console.WriteLine($"IsGameAvailableForJoining: Game {gameCode} not in waiting or in-progress status (Status: {gameRoom.Status})");
            return Task.FromResult(false);
        }

        // Game must not be full
        if (gameRoom.Players.Count >= gameRoom.MaxPlayers)
        {
            Console.WriteLine($"IsGameAvailableForJoining: Game {gameCode} is full ({gameRoom.Players.Count}/{gameRoom.MaxPlayers})");
            return Task.FromResult(false);
        }

        // For static rooms, ignore grace period - they're always available
        if (gameRoom.IsStaticRoom)
        {
            Console.WriteLine($"IsGameAvailableForJoining: Game {gameCode} is static room, always available for joining");
            return Task.FromResult(true);
        }

        // If game is in grace period (creator disconnected and no players left), check if it hasn't expired
        if (gameRoom.GracePeriodEndTime.HasValue && gameRoom.Players.Count == 0)
        {
            if (DateTime.UtcNow >= gameRoom.GracePeriodEndTime.Value)
            {
                // Grace period expired, remove the game
                Console.WriteLine($"IsGameAvailableForJoining: Game {gameCode} grace period expired, removing game");
                _storage.RemoveGameRoom(gameCode);
                return Task.FromResult(false);
            }
            else
            {
                Console.WriteLine($"IsGameAvailableForJoining: Game {gameCode} in grace period, still available");
            }
        }

        Console.WriteLine($"IsGameAvailableForJoining: Game {gameCode} is available for joining");
        return Task.FromResult(true);
    }

    public async Task<bool> LeaveGameAsync(string gameCode, string playerId)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null) return false;

        var player = gameRoom.Players.FirstOrDefault(p => p.Id == playerId);
        if (player == null) return false;

        gameRoom.Players.Remove(player);
        _storage.RemovePlayer(playerId);
        await _rockRivalsService.LeaveGamePlayerAsync(gameCode,playerId, (int)PlayerStatus.LeaveGame);

        // If creator left, assign new creator
        if (gameRoom.CreatorId == playerId && gameRoom.Players.Count > 0)
        {
            var newCreator = gameRoom.Players.First();
            newCreator.IsCreator = true;
            gameRoom.CreatorId = newCreator.Id;
        }

        // If no players left, handle based on room type
        if (gameRoom.Players.Count == 0)
        {
            if (gameRoom.IsStaticRoom)
            {
                // Static room - keep it alive, just update last activity
                // gameRoom.LastActivity = DateTime.UtcNow;
                // gameRoom.GracePeriodEndTime = null; // Clear any grace period
                // _storage.UpdateGameRoom(gameRoom);
                Console.WriteLine($"Static game {gameCode} has no players but remains available for joining");
            }
            else
            {
                // Non-static room - remove it
                //_storage.RemoveGameRoom(gameCode);
                Console.WriteLine($"Non-static game {gameCode} removed - no players remaining");
            }
             _storage.UpdateGameRoom(gameRoom);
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

    public async Task<Player?> GetNextPlayerAsync(string gameCode)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null) return null;

        var currentPlayer = await GetCurrentPlayerAsync(gameCode);
        if (currentPlayer == null) return null;

        var nextPlayerIndex = (currentPlayer.JoinOrder + 1) % gameRoom.Players.Count;
        return gameRoom.Players.FirstOrDefault(p => p.JoinOrder == nextPlayerIndex);
    }

    public async Task<bool> AdvanceTurnAsync(string gameCode)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null)
        {
            Console.WriteLine($"AdvanceTurnAsync: GameRoom not found for gameCode={gameCode}");
            return false;
        }

        // Only consider active (connected) players
        var activePlayers = gameRoom.Players
            .Where(p => p.Status != PlayerStatus.Disconnected)
            .OrderBy(p => p.JoinOrder)
            .ToList();

        if (activePlayers.Count == 0)
        {
            Console.WriteLine($"AdvanceTurnAsync: No active players in game {gameCode}, cannot advance turn");
            return false;
        }

        // Find index of current turn owner in active list
        var turnOwnerIndex = activePlayers.FindIndex(p => p.Id == gameRoom.GameState.TurnOwnerId);

        if (turnOwnerIndex == -1)
        {
            // Fallback: if TurnOwnerId is null or not active, start from first active player
            Console.WriteLine($"AdvanceTurnAsync: Turn owner not in active list, starting from first active player in game {gameCode}");
            var first = activePlayers[0];
            gameRoom.GameState.TurnOwnerId = first.Id;
            gameRoom.GameState.CurrentPlayerId = first.Id;
        }
        else
        {
            // Normal rotation: move to next active player, wrap around
            var nextPlayerIndex = (turnOwnerIndex + 1) % activePlayers.Count;
            var nextOwner = activePlayers[nextPlayerIndex];

            gameRoom.GameState.TurnOwnerId = nextOwner.Id;
            gameRoom.GameState.CurrentPlayerId = nextOwner.Id;
        }

        gameRoom.GameState.TurnStartTime = DateTime.UtcNow;
        gameRoom.GameState.CurrentPhase = TurnPhase.SelectingQuestion;
        gameRoom.CurrentTurn++;

        _storage.UpdateGameRoom(gameRoom);

        Console.WriteLine(
            $"AdvanceTurnAsync: Advanced turn to owner {gameRoom.GameState.TurnOwnerId} " +
            $"(current player={gameRoom.GameState.CurrentPlayerId}) in game {gameCode}. " +
            $"Active players: {activePlayers.Count}, Total players: {gameRoom.Players.Count}");

        return await Task.FromResult(true);
    }


    public async Task<bool> IsPlayerTurnAsync(string gameCode, string playerId)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null) return false;

        return await Task.FromResult(gameRoom.GameState.CurrentPlayerId == playerId);
    }
} 