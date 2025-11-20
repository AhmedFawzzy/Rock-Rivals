using Rock_Rivals_BackEnd.Data;
using Rock_Rivals_BackEnd.Enums;
using Rock_Rivals_BackEnd.Models.Game;
using Rock_Rivals_BackEnd.Services.Interfaces;
using System.Data;

namespace Rock_Rivals_BackEnd.Services;

public class CacheToDatabaseSyncService : ICacheToDatabaseSyncService
{
    private readonly InMemoryStorage _storage;
    private readonly IRockRivalsService _rockRivalsService;
    private readonly ILogger<CacheToDatabaseSyncService> _logger;

    public CacheToDatabaseSyncService(
        InMemoryStorage storage, 
        IRockRivalsService rockRivalsService,
        ILogger<CacheToDatabaseSyncService> logger)
    {
        _storage = storage;
        _rockRivalsService = rockRivalsService;
        _logger = logger;
    }

    public async Task SyncAllGameDataAsync()
    {
        try
        {
            _logger.LogInformation("Starting sync of all game data to database");
            
            var allGameRooms = _storage.GetAllGameRooms();
            var syncTasks = new List<Task>();
            int unsyncedGames = 0;

            foreach (var gameRoom in allGameRooms)
            {
                var syncStatus = _storage.GetSyncStatus(gameRoom.Code);
                if (!syncStatus.GameSynced || !syncStatus.PlayersSynced || !syncStatus.QuestionsSynced || !syncStatus.GameStateSynced || !syncStatus.PlayerAnswersSynced)
                {
                    unsyncedGames++;
                    syncTasks.Add(SyncGameRoomAsync(gameRoom.Code));
                }
            }

            if (unsyncedGames > 0)
            {
                await Task.WhenAll(syncTasks);
                _logger.LogInformation($"Completed sync of {unsyncedGames} unsynced game rooms out of {allGameRooms.Count} total");
            }
            else
            {
                _logger.LogInformation($"All {allGameRooms.Count} game rooms are already synced - no database operations performed");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during sync of all game data");
        }
    }

    public async Task SyncGameRoomAsync(string gameCode)
    {
        try
        {
            var gameRoom = _storage.GetGameRoom(gameCode);
            if (gameRoom == null)
            {
                _logger.LogWarning($"Game room {gameCode} not found in cache");
                return;
            }

            var syncStatus = _storage.GetSyncStatus(gameCode);
            _logger.LogInformation($"Syncing game room {gameCode} to database (Game: {syncStatus.GameSynced}, Players: {syncStatus.PlayersSynced}, Questions: {syncStatus.QuestionsSynced}, State: {syncStatus.GameStateSynced})");

            // Only sync if not already synced
            if (!syncStatus.GameSynced)
            {
                // Check if game exists in database
                var existingGame = await _rockRivalsService.GetGameByCodeAsync(gameCode);
                
                if (existingGame.Rows.Count == 0)
                {
                    // Game doesn't exist in database, create it
                    await CreateGameInDatabaseAsync(gameRoom);
                }
                else
                {
                    // Game exists, update it
                    await UpdateGameInDatabaseAsync(gameRoom, existingGame.Rows[0]);
                }
                _storage.MarkGameSynced(gameCode);
            }

            // Sync players and other related data only if not already synced
            if (!syncStatus.PlayersSynced)
            {
                await SyncPlayerDataAsync(gameCode);
            }

            if (!syncStatus.QuestionsSynced)
            {
                await SyncQuestionUsageAsync(gameCode);
            }

            if (!syncStatus.GameStateSynced)
            {
                await SyncGameStateAsync(gameCode);
            }

            if (!syncStatus.PlayerAnswersSynced)
            {
                await SyncPlayerAnswersAsync(gameCode);
            }

            _logger.LogInformation($"Successfully synced game room {gameCode} to database");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error syncing game room {gameCode} to database");
        }
    }

    public async Task SyncPlayerDataAsync(string gameCode)
    {
        try
        {
            var gameRoom = _storage.GetGameRoom(gameCode);
            if (gameRoom == null)
            {
                _logger.LogWarning($"SyncPlayerDataAsync: Game room {gameCode} not found in storage");
                return;
            }

            var gameData = await _rockRivalsService.GetGameByCodeAsync(gameCode);
            if (gameData.Rows.Count == 0)
            {
                _logger.LogWarning($"SyncPlayerDataAsync: Game {gameCode} not found in database");
                return;
            }

            var gameId = Convert.ToInt32(gameData.Rows[0]["id"]);
            
            // Get fresh list of existing players from database
            // Note: GetPlayersByGameIdAsync already filters by game_id, so all returned players are for this game
            var existingPlayers = await _rockRivalsService.GetPlayersByGameIdAsync(gameId);
            var existingPlayerIds = existingPlayers.AsEnumerable()
                .Select(p => p["player_id"]?.ToString())
                .Where(id => !string.IsNullOrEmpty(id))
                .ToHashSet();

            int newPlayersCreated = 0;
            int skippedPlayers = 0;
            
            foreach (var player in gameRoom.Players)
            {
                // Check if player already exists in database by both game_id and player_id
                if (existingPlayerIds.Contains(player.Id))
                {
                    skippedPlayers++;
                    _logger.LogDebug($"Player {player.Name} (ID: {player.Id}) already exists in database for game {gameCode}, skipping");
                    continue;
                }

                // Create new player only if it doesn't exist
                // CreatePlayerAsync now has its own duplicate check, but we check here too to avoid unnecessary calls
                var dbPlayerId = await _rockRivalsService.CreatePlayerAsync(gameId, player.Name, player.Id, player.IsCreator, player.JoinOrder);
                if (dbPlayerId > 0)
                {
                    newPlayersCreated++;
                    // Add to our set to prevent duplicate creation in the same sync run
                    existingPlayerIds.Add(player.Id);
                }
                else
                {
                    _logger.LogWarning($"Failed to create player {player.Name} (ID: {player.Id}) in database for game {gameCode}");
                }
            }

            _logger.LogInformation($"Synced players for game {gameCode}: {newPlayersCreated} created, {skippedPlayers} skipped (total in memory: {gameRoom.Players.Count})");
            _storage.MarkPlayersSynced(gameCode);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error syncing player data for game {gameCode}: {ex.Message}");
        }
    }

    public async Task SyncQuestionUsageAsync(string gameCode)
    {
        try
        {
            var gameRoom = _storage.GetGameRoom(gameCode);
            if (gameRoom == null || !gameRoom.UsedQuestionIds.Any()) return;

            var gameData = await _rockRivalsService.GetGameByCodeAsync(gameCode);
            if (gameData.Rows.Count == 0) return;

            var gameId = Convert.ToInt32(gameData.Rows[0]["id"]);

            foreach (var questionId in gameRoom.UsedQuestionIds)
            {
                // Check if question usage is already recorded
                var existingQuestions = await _rockRivalsService.GetActiveGameQuestionsByGameIdAsync(gameId);
                var questionExists = existingQuestions.AsEnumerable()
                    .Any(q => Convert.ToInt32(q["question_id"]) == questionId);

                if (!questionExists)
                {
                    // Insert question usage record
                    await _rockRivalsService.InsertActiveGameQuestionAsync(gameId, questionId, 0); // categoryId would need to be determined
                }
            }

            _logger.LogInformation($"Synced {gameRoom.UsedQuestionIds.Count} used questions for game {gameCode}");
            _storage.MarkQuestionsSynced(gameCode);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error syncing question usage for game {gameCode}");
        }
    }

    public async Task SyncGameStateAsync(string gameCode)
    {
        try
        {
            var gameRoom = _storage.GetGameRoom(gameCode);
            if (gameRoom == null) return;

            var gameData = await _rockRivalsService.GetGameByCodeAsync(gameCode);
            if (gameData.Rows.Count == 0) return;

            var gameId = Convert.ToInt32(gameData.Rows[0]["id"]);
            var currentDbStatus = Convert.ToInt32(gameData.Rows[0]["current_state"]);

            // Only update game status if it has changed
            var newState = (int)gameRoom.Status;
            if (currentDbStatus != newState)
            {
                await _rockRivalsService.UpdateGameStatusAsync(gameId, newState);
                _logger.LogInformation($"Updated game status for {gameCode} from {currentDbStatus} to {newState}");
            }

            // Update current player if game is in progress
            if (gameRoom.Status == GameStatus.InProgress && !string.IsNullOrEmpty(gameRoom.GameState.CurrentPlayerId))
            {
                var players = await _rockRivalsService.GetPlayersByGameIdAsync(gameId);
                var currentPlayer = players.AsEnumerable()
                    .FirstOrDefault(p => p["player_id"]?.ToString() == gameRoom.GameState.CurrentPlayerId);

                if (currentPlayer != null)
                {
                    var playerId = Convert.ToInt32(currentPlayer["id"]);
                    // Update player as current turn (this would need a specific method in RockRivalsService)
                    // For now, we'll update the player status
                    await _rockRivalsService.UpdatePlayerStatusAsync(gameId, playerId, (int)PlayerStatus.Active);
                }
            }

            _logger.LogInformation($"Synced game state for game {gameCode}");
            _storage.MarkGameStateSynced(gameCode);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error syncing game state for game {gameCode}");
        }
    }

    public async Task CleanupCompletedGamesAsync()
    {
        try
        {
            _logger.LogInformation("Starting cleanup of completed games from cache");

            var allGameRooms = _storage.GetAllGameRooms();
            var completedGames = allGameRooms.Where(g => g.Status == GameStatus.Ended).ToList();

            foreach (var game in completedGames)
            {
                // Sync final state to database
                await SyncGameRoomAsync(game.Code);
                
                // Remove from cache after successful sync
                _storage.RemoveGameRoom(game.Code);
                _storage.ResetSyncStatus(game.Code);
                
                _logger.LogInformation($"Cleaned up completed game {game.Code} from cache");
            }

            _logger.LogInformation($"Cleaned up {completedGames.Count} completed games from cache");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during cleanup of completed games");
        }
    }

    // Method to handle incremental updates when data changes
    public async Task HandleDataChangeAsync(string gameCode, string changeType)
    {
        try
        {
            var syncStatus = _storage.GetSyncStatus(gameCode);
            
            switch (changeType.ToLower())
            {
                case "player_joined":
                case "player_left":
                case "player_updated":
                    // Reset players sync flag to force re-sync
                    syncStatus.PlayersSynced = false;
                    _storage.UpdateSyncStatus(gameCode, syncStatus);
                    await SyncPlayerDataAsync(gameCode);
                    break;
                    
                case "question_used":
                    // Reset questions sync flag to force re-sync
                    syncStatus.QuestionsSynced = false;
                    _storage.UpdateSyncStatus(gameCode, syncStatus);
                    await SyncQuestionUsageAsync(gameCode);
                    break;
                    
                case "game_state_changed":
                case "game_status_changed":
                    // Reset game state sync flag to force re-sync
                    syncStatus.GameStateSynced = false;
                    _storage.UpdateSyncStatus(gameCode, syncStatus);
                    await SyncGameStateAsync(gameCode);
                    break;
                    
                case "game_updated":
                    // Reset game sync flag to force re-sync
                    syncStatus.GameSynced = false;
                    _storage.UpdateSyncStatus(gameCode, syncStatus);
                    await SyncGameRoomAsync(gameCode);
                    break;
                    
                case "player_answered":
                    // Reset player answers sync flag to force re-sync
                    syncStatus.PlayerAnswersSynced = false;
                    _storage.UpdateSyncStatus(gameCode, syncStatus);
                    await SyncPlayerAnswersAsync(gameCode);
                    break;
            }
            
            _logger.LogInformation($"Handled data change for game {gameCode}: {changeType}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error handling data change for game {gameCode}: {changeType}");
        }
    }

    public SyncStatus GetSyncStatus(string gameCode)
    {
        return _storage.GetSyncStatus(gameCode);
    }

    public async Task SyncPlayerAnswersAsync(string gameCode)
    {
        try
        {
            var gameRoom = _storage.GetGameRoom(gameCode);
            if (gameRoom == null) return;

            var gameData = await _rockRivalsService.GetGameByCodeAsync(gameCode);
            if (gameData.Rows.Count == 0) return;

            var gameId = Convert.ToInt32(gameData.Rows[0]["id"]);
            var players = await _rockRivalsService.GetPlayersByGameIdAsync(gameId);

            int newAnswersSynced = 0;
            
            // Get all questions that have been answered (from AllPlayerAnswers tracking)
            var answeredQuestions = gameRoom.GameState.AllPlayerAnswers.Keys.ToList();
            
            // For each answered question, sync the player answers
            foreach (var questionId in answeredQuestions)
            {
                // Get all existing answers for this game in the database
                var existingAnswers = await _rockRivalsService.GetGamePlayerAnswersByGameIdAsync(gameId);
                var existingAnswerPlayerIds = existingAnswers.AsEnumerable()
                    .Where(a => Convert.ToInt32(a["question_id"]) == questionId)
                    .Select(a => Convert.ToInt32(a["turn_player_id"]))
                    .ToList();
                
                // Get the answers for this question from the game state
                var questionAnswers = gameRoom.GameState.AllPlayerAnswers[questionId];
                
                // For each player who answered this question
                foreach (var playerAnswer in questionAnswers)
                {
                    var playerId = playerAnswer.Key;
                    var answerIndex = playerAnswer.Value;
                    
                    // Find the player in the database
                    var dbPlayer = players.AsEnumerable()
                        .FirstOrDefault(p => p["player_id"]?.ToString() == playerId);
                    
                    if (dbPlayer != null)
                    {
                        var dbPlayerId = Convert.ToInt32(dbPlayer["id"]);
                        
                        // Check if this player's answer for this question is already recorded
                        var answerExists = existingAnswerPlayerIds.Contains(dbPlayerId);
                        
                        if (!answerExists)
                        {
                            // Get question data from database to determine correctness
                            var questionData = await _rockRivalsService.GetQuestionByIdAsync(questionId);
                            var questionOptions = await _rockRivalsService.GetQuestionOptionsByQuestionIdAsync(questionId);
                            
                            // Find the correct answer index
                            int correctAnswerIndex = -1;
                            int points = 0;
                            for (int i = 0; i < questionOptions.Rows.Count; i++)
                            {
                                var option = questionOptions.Rows[i];
                                if (Convert.ToBoolean(option["is_correct"]))
                                {
                                    correctAnswerIndex = i;
                                    break;
                                }
                            }
                            
                            // Get points from question data
                            if (questionData.Rows.Count > 0)
                            {
                                points = Convert.ToInt32(questionData.Rows[0]["points"]);
                            }
                            
                            var isCorrect = answerIndex == correctAnswerIndex;
                            var finalPoints = isCorrect ? points : 0;
                            
                            // Get next player ID (simplified - could be improved)
                            var nextPlayerId = gameRoom.Players
                                .Where(p => p.Id != playerId)
                                .FirstOrDefault()?.Id ?? playerId;
                            
                            var nextDbPlayer = players.AsEnumerable()
                                .FirstOrDefault(p => p["player_id"]?.ToString() == nextPlayerId);
                            var nextDbPlayerId = nextDbPlayer != null ? Convert.ToInt32(nextDbPlayer["id"]) : dbPlayerId;
                            
                            // Insert the player answer
                            await _rockRivalsService.InsertGamePlayerAnswerAsync(
                                gameId, 
                                dbPlayerId, 
                                nextDbPlayerId, 
                                questionId, 
                                answerIndex, 
                                isCorrect ? 1 : 0, 
                                finalPoints, 
                                0 // timeTakenSeconds - could be tracked if needed
                            );
                            
                            newAnswersSynced++;
                            _logger.LogInformation($"Synced answer for player {playerId} on question {questionId}: {(isCorrect ? "Correct" : "Incorrect")} ({finalPoints} points)");
                        }
                    }
                }
            }

            _logger.LogInformation($"Synced {newAnswersSynced} new player answers for game {gameCode}");
            _storage.MarkPlayerAnswersSynced(gameCode);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error syncing player answers for game {gameCode}");
        }
    }

    private async Task CreateGameInDatabaseAsync(GameRoom gameRoom)
    {
        try
        {
            // Create the game
            var gameId = await _rockRivalsService.CreateGameAsync(
                gameRoom.CreatorId,
                gameRoom.Name,
                gameRoom.CreatorId, // creatorName - would need to get from player
                gameRoom.MaxPlayers,
                gameRoom.Code
            );

            if (gameId == 0)
            {
                _logger.LogError($"Failed to create game {gameRoom.Code} in database");
                return;
            }

            // Get existing players to avoid duplicates (in case game was partially created)
            // Note: GetPlayersByGameIdAsync already filters by game_id, so all returned players are for this game
            var existingPlayers = await _rockRivalsService.GetPlayersByGameIdAsync(gameId);
            var existingPlayerIds = existingPlayers.AsEnumerable()
                .Select(p => p["player_id"]?.ToString())
                .Where(id => !string.IsNullOrEmpty(id))
                .ToHashSet();

            // Create the creator player (if not already exists)
            var creator = gameRoom.Players.FirstOrDefault(p => p.IsCreator);
            if (creator != null && !existingPlayerIds.Contains(creator.Id))
            {
                await _rockRivalsService.CreatePlayerAsync(gameId, creator.Name, creator.Id, true, creator.JoinOrder);
                existingPlayerIds.Add(creator.Id);
            }

            // Add other players (if not already exist)
            foreach (var player in gameRoom.Players.Where(p => !p.IsCreator))
            {
                if (!existingPlayerIds.Contains(player.Id))
                {
                    await _rockRivalsService.CreatePlayerAsync(gameId, player.Name, player.Id, false, player.JoinOrder);
                    existingPlayerIds.Add(player.Id);
                }
            }

            // Add selected categories
            foreach (var categoryId in gameRoom.SelectedCategories)
            {
                await _rockRivalsService.AddCategoryToGameAsync(gameId, categoryId);
            }

            _logger.LogInformation($"Created game {gameRoom.Code} in database with ID {gameId}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error creating game {gameRoom.Code} in database: {ex.Message}");
        }
    }

    private async Task UpdateGameInDatabaseAsync(GameRoom gameRoom, DataRow existingGameRow)
    {
        try
        {
            var gameId = Convert.ToInt32(existingGameRow["id"]);
            
            // Update game status
            await _rockRivalsService.UpdateGameStatusAsync(gameId, (int)gameRoom.Status);

            // Update game details if needed
            await _rockRivalsService.UpdateActiveGameAsync(
                gameId,
                gameRoom.Code,
                gameRoom.Name,
                gameRoom.IsPublic ? 1 : 0, // type
                (int)gameRoom.Status,
                Convert.ToInt32(gameRoom.CreatorId),
                "", // ip_address
                1, // is_active
                gameRoom.Status == GameStatus.Ended ? 1 : 0, // is_completed
                gameRoom.CreatedAt, // started_at
                gameRoom.Status == GameStatus.Ended ? DateTime.UtcNow : null // completed_at
            );

            _logger.LogInformation($"Updated game {gameRoom.Code} in database");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error updating game {gameRoom.Code} in database");
        }
    }
}
