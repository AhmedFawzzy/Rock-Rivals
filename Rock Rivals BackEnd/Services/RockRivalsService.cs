using Rock_Rivals_BackEnd.Services.Interfaces;
using System.Data;
using System.Diagnostics;

namespace Rock_Rivals_BackEnd.Services;

public class RockRivalsService : IRockRivalsService
{
    private readonly IDatabaseService _databaseService;
    private readonly ILogger<RockRivalsService> _logger;
    private readonly IApplicationLogger? _appLogger;

    public RockRivalsService(IDatabaseService databaseService, ILogger<RockRivalsService> logger, IApplicationLogger? appLogger = null)
    {
        _databaseService = databaseService;
        _logger = logger;
        _appLogger = appLogger;
    }

    #region Hub Operations (Main Game Operations)

    public async Task<int> CreateGameAsync(string creatorId, string gameName, string creatorName, int maxPlayers = 4, string code = "")
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("RockRivalsService", nameof(RockRivalsService), nameof(CreateGameAsync), new Dictionary<string, object?> { ["creatorId"] = creatorId, ["gameName"] = gameName, ["maxPlayers"] = maxPlayers, ["code"] = code }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "create-game" },
                { "@code", code },
                { "@title", gameName },
                { "@type", 1 }, // Public game
                { "@current_state", 1 }, // Waiting
                { "@creator_player_id", creatorId }, // Will be set after player creation
                { "@ip_address", DBNull.Value },
                { "@is_active", 1 },
                { "@is_completed", 0 },
                { "@total_no_of_players", maxPlayers }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Hub", parameters);
            
            if (result.Rows.Count > 0)
            {
                var gameId = Convert.ToInt32(result.Rows[0]["id"]);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("RockRivalsService", nameof(RockRivalsService), nameof(CreateGameAsync), new { gameId }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return gameId;
            }
            
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("RockRivalsService", nameof(RockRivalsService), nameof(CreateGameAsync), 0, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }
            return 0;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error creating game using hub stored procedure");
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("RockRivalsService", $"Exception in {nameof(CreateGameAsync)}", ex, new Dictionary<string, object?> { ["creatorId"] = creatorId, ["gameName"] = gameName }, correlationId);
            }
            return 0;
        }
    }

    public async Task<int> CreatePlayerAsync(int gameId, string playerName, string playerId, bool isCreator, int joinOrder)
    {
        try
        {
            // First check if player already exists to prevent duplicates
            // Note: GetPlayersByGameIdAsync already filters by game_id, so we only need to check player_id
            var existingPlayers = await GetPlayersByGameIdAsync(gameId);
            var existingPlayer = existingPlayers.AsEnumerable()
                .FirstOrDefault(p => p["player_id"]?.ToString() == playerId);
            
            if (existingPlayer != null)
            {
                _logger.LogWarning($"Player {playerName} (ID: {playerId}) already exists in game {gameId}, skipping creation");
                return Convert.ToInt32(existingPlayer["id"]);
            }

            var parameters = new Dictionary<string, object>
            {
                { "@action", "insert-player" },
                { "@game_id", gameId },
                { "@player_id", playerId }, // Using the predefined player ID
                { "@player_name", "Player"+joinOrder },
                { "@join_order", joinOrder+1 }, // Use the correct join order from memory (no +1)
                { "@player_status", 1 }, // Active
                { "@points", 0 },
                { "@questions_answered", 0 },
                { "@correct_answers", 0 },
                { "@is_current_turn", isCreator ? 1 : 0 }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Hub", parameters);
            
            if (result.Rows.Count > 0)
            {
                var createdId = Convert.ToInt32(result.Rows[0]["id"]);
                _logger.LogInformation($"Created player {playerName} (ID: {playerId}) in game {gameId} with join order {joinOrder}, DB ID: {createdId}");
                return createdId;
            }
            
            return 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error creating player {playerName} (ID: {playerId}) in game {gameId}: {ex.Message}");
            return 0;
        }
    }

    public async Task<bool> AddCategoryToGameAsync(int gameId, int categoryId)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "add-category-to-game" },
                { "@game_id", gameId },
                { "@category_id", categoryId }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Hub", parameters);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding category to game using hub stored procedure");
            return false;
        }
    }

    public async Task<bool> UpdateGameStatusAsync(int gameId, int newState)
    {
        try
        {
            // Validate inputs before calling stored procedure
            if (gameId <= 0)
            {
                _logger.LogWarning($"Invalid game ID ({gameId}) provided to UpdateGameStatusAsync. Skipping database update.");
                return false;
            }

            if (newState <= 0)
            {
                _logger.LogWarning($"Invalid state ({newState}) provided for game ID {gameId}. Skipping database update. State must be greater than 0.");
                return false;
            }

            var parameters = new Dictionary<string, object>
            {
                { "@action", "update-game-status" },
                { "@id", gameId },
                { "@current_state", newState }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Hub", parameters);
            return result.Rows.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error updating game status for game ID {gameId} to state {newState} using hub stored procedure");
            return false;
        }
    }

    public async Task<bool> UpdatePlayerStatusAsync(int gameId, int playerId, int newStatus)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "update-player-status" },
                { "@id", playerId },
                { "@player_status", newStatus }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Hub", parameters);
            return result.Rows.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating player status using hub stored procedure");
            return false;
        }
    }

    public async Task<bool> UpdatePlayerConnectionIdAsync(int gameId, string playerId, string connectionId)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "update-connection-id" },
                { "@id", playerId },
                { "@connection_id", connectionId }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Hub", parameters);
            return result.Rows.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating player connection ID using hub stored procedure");
            return false;
        }
    }

    #endregion

    #region Data Retrieval

    public async Task<DataTable> GetGameByCodeAsync(string gameCode)
    {
        try
        {
            // Since select-by-code doesn't exist in the SP, we'll get all games and filter
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-all" }
            };

            var allGames = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Active_Game", parameters);
            
            // Filter for the specific game code
            var filteredRows = allGames.AsEnumerable()
                .Where(row => row.Field<string>("code") == gameCode);
            
            if (filteredRows.Any())
            {
                var resultTable = allGames.Clone();
                foreach (var row in filteredRows)
                {
                    resultTable.ImportRow(row);
                }
                return resultTable;
            }
            
            return new DataTable(); // Return empty table if not found
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting game by code");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetGameByIdAsync(int gameId)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-id" },
                { "@id", gameId }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Active_Game", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting game by ID");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetPlayersByGameIdAsync(int gameId)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-game-id" },
                { "@game_id", gameId }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Active_Game_Players", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting players by game ID: {Message}", ex.Message);
            _logger.LogError(ex, "Stack trace: {StackTrace}", ex.StackTrace);
            return new DataTable();
        }
    }

    public async Task<DataTable> GetCategoriesByGameIdAsync(int gameId)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-game_id" },
                { "@game_id", gameId }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Active_Game_Categories", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting categories by game ID");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetPlayerByIdAsync(int playerId)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-id" },
                { "@id", playerId }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Active_Game_Players", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting player by ID");
            return new DataTable();
        }
    }

    #endregion

    #region Active Game Operations

    public async Task<bool> UpdateActiveGameAsync(int id, string code, string title, int type, int currentState, int creatorPlayerId, string ipAddress, int isActive, int isCompleted, DateTime? startedAt, DateTime? completedAt)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "update" },
                { "@id", id },
                { "@code", code },
                { "@title", title },
                { "@type", type },
                { "@current_state", currentState },
                { "@creator_player_id", creatorPlayerId },
                { "@ip_address", ipAddress },
                { "@is_active", isActive },
                { "@is_completed", isCompleted },
                { "@started_at", startedAt ?? (object)DBNull.Value },
                { "@completed_at", completedAt ?? (object)DBNull.Value }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Active_Game", parameters);
            return result.Rows.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating active game");
            return false;
        }
    }

    public async Task<bool> DeleteActiveGameAsync(int id)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "delete" },
                { "@id", id }
            };

            await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Active_Game", parameters);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting active game");
            return false;
        }
    }

    public async Task<bool> EndGameAsync(int id)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "endgame" },
                { "@id", id }
            };

            await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Active_Game", parameters);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error ending game");
            return false;
        }
    }

    public async Task<DataTable> GetAllActiveGamesAsync()
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-all" }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Active_Game", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting all active games");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetActiveGamesByUserIdAsync(string userId)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-user-id" },
                { "@user_id", userId }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Active_Game", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting active games by user ID");
            return new DataTable();
        }
    }

    public async Task<DataTable> CheckPlayerActiveGameAsync(string playerId)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "check-player-active-game" },
                { "@player_id", playerId }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Hub", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking player active game");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetActiveGameByCodeAsync(string gameCode)
    {
        try
        {
            // Try to use select-by-code if available, otherwise filter all games
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-code" },
                { "@code", gameCode }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Active_Game", parameters);
            
            // If select-by-code is not supported and returns empty, fallback to filtering all games
            if (result.Rows.Count == 0)
            {
                _logger.LogWarning($"select-by-code action not supported, falling back to filtering all games");
                var allGamesParams = new Dictionary<string, object>
                {
                    { "@action", "select-all" }
                };
                
                var allGames = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Active_Game", allGamesParams);
                
                // Filter for the specific game code
                var filteredRows = allGames.AsEnumerable()
                    .Where(row => row.Field<string>("code") == gameCode);
                
                if (filteredRows.Any())
                {
                    var resultTable = allGames.Clone();
                    foreach (var row in filteredRows)
                    {
                        resultTable.ImportRow(row);
                    }
                    return resultTable;
                }
            }
            
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error getting active game by code: {gameCode}");
            return new DataTable();
        }
    }

    #endregion

    #region Active Game Categories Operations

    public async Task<bool> UpdateActiveGameCategoryAsync(int id, int gameId, int categoryId)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "update" },
                { "@id", id },
                { "@game_id", gameId },
                { "@category_id", categoryId }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Active_Game_Categories", parameters);
            return result.Rows.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating active game category");
            return false;
        }
    }

    public async Task<bool> DeleteActiveGameCategoryAsync(int id)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "delete" },
                { "@id", id }
            };

            await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Active_Game_Categories", parameters);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting active game category");
            return false;
        }
    }

    public async Task<DataTable> GetAllActiveGameCategoriesAsync()
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-all" }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Active_Game_Categories", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting all active game categories");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetActiveGameCategoryByIdAsync(int id)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-id" },
                { "@id", id }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Active_Game_Categories", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting active game category by ID");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetActiveGameCategoriesByGameIdAsync(int gameId)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-game_id" },
                { "@game_id", gameId }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Active_Game_Categories", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting active game categories by game ID");
            return new DataTable();
        }
    }

    #endregion

    #region Active Game Players Operations

    public async Task<bool> UpdateActiveGamePlayerAsync(int id, int gameId, int playerId, string playerName, int joinOrder, int playerStatus, int points, int questionsAnswered, int correctAnswers, int isCurrentTurn, DateTime? joinedDate, DateTime? leftDate)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "update" },
                { "@id", id },
                { "@game_id", gameId },
                { "@player_id", playerId },
                { "@player_name", playerName },
                { "@join_order", joinOrder },
                { "@player_status", playerStatus },
                { "@points", points },
                { "@questions_answered", questionsAnswered },
                { "@correct_answers", correctAnswers },
                { "@is_current_turn", isCurrentTurn },
                { "@joined_date", joinedDate ?? (object)DBNull.Value },
                { "@left_date", leftDate ?? (object)DBNull.Value }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Active_Game_Players", parameters);
            return result.Rows.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating active game player");
            return false;
        }
    }

    public async Task<bool> DeleteActiveGamePlayerAsync(int id)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "delete" },
                { "@id", id }
            };

            await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Active_Game_Players", parameters);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting active game player");
            return false;
        }
    }

    public async Task<DataTable> GetAllActiveGamePlayersAsync()
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-all" }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Active_Game_Players", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting all active game players");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetActiveGamePlayerByIdAsync(int id)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-id" },
                { "@id", id }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Active_Game_Players", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting active game player by ID");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetActiveGamePlayersByGameIdAsync(int gameId)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-game-id" },
                { "@game_id", gameId }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Active_Game_Players", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting active game players by game ID");
            return new DataTable();
        }
    }

    public async Task<bool> UpdateActiveGamePlayerStatusAsync(int playerRecordId, int newStatus)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "update-player-status" },
                { "@id", playerRecordId },
                { "@player_status", newStatus }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Active_Game_Players", parameters);
            return result.Rows.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating active game player status");
            return false;
        }
    }

    public async Task<bool> LeaveGamePlayerAsync(string gameCode, string playerId, int playerStatus)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "leave-game" },
                { "@id", 1 }, // Required by SP validation
                { "@code", gameCode },
                { "@player_id", playerId },
                { "@player_status", playerStatus }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Hub", parameters);
            return result.Rows.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing leave game for player");
            return false;
        }
    }

    #endregion

    #region Active Game Questions Operations

    public async Task<bool> InsertActiveGameQuestionAsync(int gameId, int questionId, int categoryId)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "insert" },
                { "@game_id", gameId },
                { "@question_id", questionId },
                { "@category_id", categoryId },
                { "@is_selected", 0 }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Active_Game_Questions", parameters);
            return result.Rows.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inserting active game question");
            return false;
        }
    }

    public async Task<bool> UpdateActiveGameQuestionAsync(int id, int gameId, int questionId, int isSelected, DateTime? selectedDate, int categoryId)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "update" },
                { "@id", id },
                { "@game_id", gameId },
                { "@question_id", questionId },
                { "@is_selected", isSelected },
                { "@selected_date", selectedDate ?? (object)DBNull.Value },
                { "@category_id", categoryId }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Active_Game_Questions", parameters);
            return result.Rows.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating active game question");
            return false;
        }
    }

    public async Task<bool> DeleteActiveGameQuestionAsync(int id)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "delete" },
                { "@id", id }
            };

            await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Active_Game_Questions", parameters);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting active game question");
            return false;
        }
    }

    public async Task<DataTable> GetAllActiveGameQuestionsAsync()
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-all" }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Active_Game_Questions", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting all active game questions");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetActiveGameQuestionByIdAsync(int id)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-id" },
                { "@id", id }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Active_Game_Questions", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting active game question by ID");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetActiveGameQuestionsByGameIdAsync(int gameId)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-game_id" },
                { "@game_id", gameId }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Active_Game_Questions", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting active game questions by game ID");
            return new DataTable();
        }
    }

    #endregion

    #region Categories Operations

    public async Task<bool> InsertCategoryAsync(string title, string description, int isActive, int parentId, int isEnabled, string entryUser)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "insert" },
                { "@title", title },
                { "@description", description },
                { "@is_active", isActive },
                { "@parent_id", parentId },
                { "@is_enabled", isEnabled },
                { "@entry_user", entryUser }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Categories", parameters);
            return result.Rows.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inserting category");
            return false;
        }
    }

    public async Task<bool> UpdateCategoryAsync(int id, string title, string description, int isActive, int parentId, int isEnabled, string updateUser)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "update" },
                { "@id", id },
                { "@title", title },
                { "@description", description },
                { "@is_active", isActive },
                { "@parent_id", parentId },
                { "@is_enabled", isEnabled },
                { "@update_user", updateUser }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Categories", parameters);
            return result.Rows.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating category");
            return false;
        }
    }

    public async Task<bool> DeleteCategoryAsync(int id)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "delete" },
                { "@id", id }
            };

            await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Categories", parameters);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting category");
            return false;
        }
    }

    public async Task<DataTable> GetAllCategoriesAsync()
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-all" }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Categories", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting all categories");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetCategoryByIdAsync(int id)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-id" },
                { "@id", id }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Categories", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting category by ID");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetActiveCategoriesAsync()
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-active" }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Categories", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting active categories");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetCategoriesByParentAsync(int parentId)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-parent" },
                { "@parent_id", parentId }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Categories", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting categories by parent");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetEnabledCategoriesAsync()
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-enabled" }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Categories", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting enabled categories");
            return new DataTable();
        }
    }

    #endregion

    #region Game Player Answers Operations

    public async Task<bool> InsertGamePlayerAnswerAsync(int gameId, int turnPlayerId, int nextPlayerId, int questionId, int selectedOptionId, int isCorrect, int points, int timeTakenSeconds)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "insert" },
                { "@game_id", gameId },
                { "@turn_player_id", turnPlayerId },
                { "@next_player_id", nextPlayerId },
                { "@question_id", questionId },
                { "@selected_option_id", selectedOptionId },
                { "@is_correct", isCorrect },
                { "@points", points },
                { "@time_taken_seconds", timeTakenSeconds }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Game_Player_Answers", parameters);
            return result.Rows.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inserting game player answer");
            return false;
        }
    }

    public async Task<bool> UpdateGamePlayerAnswerAsync(int id, int gameId, int turnPlayerId, int nextPlayerId, int questionId, int selectedOptionId, int isCorrect, int points, int timeTakenSeconds)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "update" },
                { "@id", id },
                { "@game_id", gameId },
                { "@turn_player_id", turnPlayerId },
                { "@next_player_id", nextPlayerId },
                { "@question_id", questionId },
                { "@selected_option_id", selectedOptionId },
                { "@is_correct", isCorrect },
                { "@points", points },
                { "@time_taken_seconds", timeTakenSeconds }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Game_Player_Answers", parameters);
            return result.Rows.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating game player answer");
            return false;
        }
    }

    public async Task<bool> DeleteGamePlayerAnswerAsync(int id)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "delete" },
                { "@id", id }
            };

            await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Game_Player_Answers", parameters);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting game player answer");
            return false;
        }
    }

    public async Task<DataTable> GetAllGamePlayerAnswersAsync()
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-all" }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Game_Player_Answers", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting all game player answers");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetGamePlayerAnswerByIdAsync(int id)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-id" },
                { "@id", id }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Game_Player_Answers", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting game player answer by ID");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetGamePlayerAnswersByGameIdAsync(int gameId)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-game-id" },
                { "@game_id", gameId }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Game_Player_Answers", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting game player answers by game ID");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetGamePlayerAnswersByPlayerIdAsync(int playerId)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-player-id" },
                { "@turn_player_id", playerId }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Game_Player_Answers", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting game player answers by player ID");
            return new DataTable();
        }
    }

    #endregion

    #region Game Rounds Operations

    public async Task<bool> InsertGameRoundAsync(int gameId, int points, int isAnswered, int isCorrect, int turnPlayerId, int nextPlayerId)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "insert" },
                { "@game_id", gameId },
                { "@points", points },
                { "@is_answered", isAnswered },
                { "@is_correct", isCorrect },
                { "@turn_player_id", turnPlayerId },
                { "@next_player_id", nextPlayerId }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Game_Rounds", parameters);
            return result.Rows.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inserting game round");
            return false;
        }
    }

    public async Task<bool> UpdateGameRoundAsync(int id, int gameId, int points, int isAnswered, int isCorrect, int turnPlayerId, int nextPlayerId)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "update" },
                { "@id", id },
                { "@game_id", gameId },
                { "@points", points },
                { "@is_answered", isAnswered },
                { "@is_correct", isCorrect },
                { "@turn_player_id", turnPlayerId },
                { "@next_player_id", nextPlayerId }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Game_Rounds", parameters);
            return result.Rows.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating game round");
            return false;
        }
    }

    public async Task<bool> DeleteGameRoundAsync(int id)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "delete" },
                { "@id", id }
            };

            await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Game_Rounds", parameters);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting game round");
            return false;
        }
    }

    public async Task<DataTable> GetAllGameRoundsAsync()
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-all" }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Game_Rounds", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting all game rounds");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetGameRoundByIdAsync(int id)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-id" },
                { "@id", id }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Game_Rounds", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting game round by ID");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetGameRoundsByGameIdAsync(int gameId)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-game_id" },
                { "@game_id", gameId }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Game_Rounds", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting game rounds by game ID");
            return new DataTable();
        }
    }

    #endregion

    #region Question Options Operations

    public async Task<bool> InsertQuestionOptionAsync(int questionId, string optionText, int isCorrect, int optionOrder)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "insert" },
                { "@question_id", questionId },
                { "@option_text", optionText },
                { "@is_correct", isCorrect },
                { "@option_order", optionOrder }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Question_Options", parameters);
            return result.Rows.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inserting question option");
            return false;
        }
    }

    public async Task<bool> UpdateQuestionOptionAsync(int id, int questionId, string optionText, int isCorrect, int optionOrder)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "update" },
                { "@id", id },
                { "@question_id", questionId },
                { "@option_text", optionText },
                { "@is_correct", isCorrect },
                { "@option_order", optionOrder }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Question_Options", parameters);
            return result.Rows.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating question option");
            return false;
        }
    }

    public async Task<bool> DeleteQuestionOptionAsync(int id)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "delete" },
                { "@id", id }
            };

            await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Question_Options", parameters);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting question option");
            return false;
        }
    }

    public async Task<DataTable> GetAllQuestionOptionsAsync()
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-all" }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Question_Options", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting all question options");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetQuestionOptionByIdAsync(int id)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-id" },
                { "@id", id }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Question_Options", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting question option by ID");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetQuestionOptionsByQuestionIdAsync(int questionId)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-question" },
                { "@question_id", questionId }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Question_Options", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting question options by question ID");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetCorrectQuestionOptionsAsync(int questionId)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-correct" },
                { "@question_id", questionId }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Question_Options", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting correct question options");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetQuestionOptionsByOrderAsync(int optionOrder)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-order" },
                { "@option_order", optionOrder }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Question_Options", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting question options by order");
            return new DataTable();
        }
    }

    #endregion

    #region Questions Operations

    public async Task<bool> InsertQuestionAsync(int categoryId, string title, int points, int difficultyLevel, int isActive, string entryUser)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "insert" },
                { "@category_id", categoryId },
                { "@title", title },
                { "@points", points },
                { "@difficulty_level", difficultyLevel },
                { "@is_active", isActive },
                { "@entry_user", entryUser }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Questions", parameters);
            return result.Rows.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inserting question");
            return false;
        }
    }

    public async Task<bool> UpdateQuestionAsync(int id, int categoryId, string title, int points, int difficultyLevel, int isActive, string updateUser)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "update" },
                { "@id", id },
                { "@category_id", categoryId },
                { "@title", title },
                { "@points", points },
                { "@difficulty_level", difficultyLevel },
                { "@is_active", isActive },
                { "@entry_user", updateUser }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Questions", parameters);
            return result.Rows.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating question");
            return false;
        }
    }

    public async Task<bool> DeleteQuestionAsync(int id)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "delete" },
                { "@id", id }
            };

            await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Questions", parameters);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting question");
            return false;
        }
    }

    public async Task<DataTable> GetAllQuestionsAsync()
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-all" }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Questions", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting all questions");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetQuestionByIdAsync(int id)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-id" },
                { "@id", id }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Questions", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting question by ID");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetQuestionsByCategoryAsync(int categoryId)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-category" },
                { "@category_id", categoryId }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Questions", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting questions by category");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetActiveQuestionsAsync()
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-active" }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Questions", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting active questions");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetQuestionsByDifficultyAsync(int difficultyLevel)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-difficulty" },
                { "@difficulty_level", difficultyLevel }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Questions", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting questions by difficulty");
            return new DataTable();
        }
    }

    #endregion

    #region Missing Hub Operations

    public async Task<bool> CreateGameCategoryAsync(int gameId, int categoryId)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "create-game-category" },
                { "@game_id", gameId },
                { "@category_id", categoryId }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Hub", parameters);
            return result.Rows.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating game category using hub stored procedure");
            return false;
        }
    }

    #endregion

    #region Missing Manage Active Game Operations

    public async Task<DataTable> GetActiveGamesAsync()
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-active-games" }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Manage_Active_Game", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting active games");
            return new DataTable();
        }
    }

    #endregion

    #region Missing Definition Active Game Operations

    public async Task<bool> InsertActiveGameAsync(string code, string title, int type, int currentState, int creatorPlayerId, string ipAddress, int isActive, int isCompleted, DateTime? startedAt, DateTime? completedAt)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "insert" },
                { "@code", code },
                { "@title", title },
                { "@type", type },
                { "@current_state", currentState },
                { "@creator_player_id", creatorPlayerId },
                { "@ip_address", ipAddress },
                { "@is_active", isActive },
                { "@is_completed", isCompleted },
                { "@started_at", startedAt ?? (object)DBNull.Value },
                { "@completed_at", completedAt ?? (object)DBNull.Value }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Active_Game", parameters);
            return result.Rows.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inserting active game");
            return false;
        }
    }

    public async Task<DataTable> GetActiveGameByIdAsync(int id)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "select-by-id" },
                { "@id", id }
            };

            return await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Active_Game", parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting active game by ID");
            return new DataTable();
        }
    }

    #endregion

    #region Missing Definition Active Game Categories Operations

    public async Task<bool> InsertActiveGameCategoryAsync(int gameId, int categoryId)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "insert" },
                { "@game_id", gameId },
                { "@category_id", categoryId }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Active_Game_Categories", parameters);
            return result.Rows.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inserting active game category");
            return false;
        }
    }





    #endregion

    #region Missing Definition Active Game Players Operations

    public async Task<bool> InsertActiveGamePlayerAsync(int gameId, int playerId, string playerName, int joinOrder, int playerStatus, int points, int questionsAnswered, int correctAnswers, int isCurrentTurn, DateTime? joinedDate, DateTime? leftDate)
    {
        try
        {
            var parameters = new Dictionary<string, object>
            {
                { "@action", "insert" },
                { "@game_id", gameId },
                { "@player_id", playerId },
                { "@player_name", playerName },
                { "@join_order", joinOrder },
                { "@player_status", playerStatus },
                { "@points", points },
                { "@questions_answered", questionsAnswered },
                { "@correct_answers", correctAnswers },
                { "@is_current_turn", isCurrentTurn },
                { "@joined_date", joinedDate ?? (object)DBNull.Value },
                { "@left_date", leftDate ?? (object)DBNull.Value }
            };

            var result = await _databaseService.ExecuteStoredProcedureAsync("Rock_Rivals_Definition_Active_Game_Players", parameters);
            return result.Rows.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inserting active game player");
            return false;
        }
    }





    #endregion

    #region Missing Definition Active Game Questions Operations





    #endregion

    #region Missing Definition Categories Operations



    #endregion

    #region Missing Definition Game Player Answers Operations







    #endregion

    #region Missing Definition Game Rounds Operations





    #endregion

    #region Missing Definition Question Options Operations









    #endregion

    #region Missing Definition Questions Operations









    #endregion

    #region Game States Operations

    public async Task<DataTable> GetAllGameStatesAsync()
    {
        try
        {
            var query = "SELECT [id], [title], [description], [is_active] FROM [OnlineGame3_DB].[dbo].[Rock_Rivals_Game_States] ORDER BY [id]";
            return await _databaseService.ExecuteQueryAsync(query);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting all game states");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetGameStateByIdAsync(int id)
    {
        try
        {
            var query = "SELECT [id], [title], [description], [is_active] FROM [OnlineGame3_DB].[dbo].[Rock_Rivals_Game_States] WHERE [id] = @id";
            var parameters = new Dictionary<string, object>
            {
                { "@id", id }
            };
            return await _databaseService.ExecuteQueryAsync(query, parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting game state by id");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetActiveGameStatesAsync()
    {
        try
        {
            var query = "SELECT [id], [title], [description], [is_active] FROM [OnlineGame3_DB].[dbo].[Rock_Rivals_Game_States] WHERE [is_active] = 1 ORDER BY [id]";
            return await _databaseService.ExecuteQueryAsync(query);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting active game states");
            return new DataTable();
        }
    }

    #endregion

    #region Timer Summary Operations

    public async Task<DataTable> GetActiveTimerSummariesAsync()
    {
        try
        {
            var query = "SELECT [id], [state_id], [timer_type], [duration], [timeout_action], [is_active] FROM [OnlineGame3_DB].[dbo].[Rock_Rivals_Timer_Summary] WHERE [is_active] = 1 ORDER BY [state_id]";
            return await _databaseService.ExecuteQueryAsync(query);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting active timer summaries");
            return new DataTable();
        }
    }

    public async Task<DataTable> GetTimerSummaryByStateIdAsync(int stateId)
    {
        try
        {
            var query = "SELECT [id], [state_id], [timer_type], [duration], [timeout_action], [is_active] FROM [OnlineGame3_DB].[dbo].[Rock_Rivals_Timer_Summary] WHERE [state_id] = @stateId AND [is_active] = 1";
            var parameters = new Dictionary<string, object>
            {
                { "@stateId", stateId }
            };
            return await _databaseService.ExecuteQueryAsync(query, parameters);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error getting timer summary for state {stateId}");
            return new DataTable();
        }
    }

    #endregion
}
