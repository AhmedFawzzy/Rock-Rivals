using Rock_Rivals_BackEnd.Models.Game;
using Rock_Rivals_BackEnd.Models.Logging;
using Rock_Rivals_BackEnd.Models.Questions;

namespace Rock_Rivals_BackEnd.Services.Interfaces;

public interface IGameStateLogger
{
    /// <summary>
    /// Log a general game event
    /// </summary>
    Task LogGameEventAsync(string gameCode, string eventType, object? eventData = null, Dictionary<string, object>? metadata = null);

    /// <summary>
    /// Log game creation
    /// </summary>
    Task LogGameCreatedAsync(GameRoom gameRoom, string creatorId);

    /// <summary>
    /// Log player joining the game
    /// </summary>
    Task LogPlayerJoinedAsync(GameRoom gameRoom, Player player);

    /// <summary>
    /// Log player leaving the game
    /// </summary>
    Task LogPlayerLeftAsync(string gameCode, Player player, string reason = "");

    /// <summary>
    /// Log player disconnection
    /// </summary>
    Task LogPlayerDisconnectedAsync(string gameCode, Player player, string reason = "");

    /// <summary>
    /// Log player reconnection
    /// </summary>
    Task LogPlayerReconnectedAsync(GameRoom gameRoom, Player player);

    /// <summary>
    /// Log game start
    /// </summary>
    Task LogGameStartedAsync(GameRoom gameRoom);

    /// <summary>
    /// Log category selection
    /// </summary>
    Task LogCategoriesSelectedAsync(string gameCode, List<Category> categories);

    /// <summary>
    /// Log turn start
    /// </summary>
    Task LogTurnStartedAsync(GameRoom gameRoom, Player currentPlayer, bool playerContinues = false);

    /// <summary>
    /// Log question selection
    /// </summary>
    Task LogQuestionSelectedAsync(GameRoom gameRoom, QuestionCard question, Player selector);

    /// <summary>
    /// Log player answer submission
    /// </summary>
    Task LogAnswerSubmittedAsync(GameRoom gameRoom, QuestionCard question, Player player, int answerIndex, bool isCorrect, int pointsAwarded);

    /// <summary>
    /// Log question completion
    /// </summary>
    Task LogQuestionCompletedAsync(GameRoom gameRoom, QuestionCard question, Dictionary<string, int> playerAnswers, List<Player> correctPlayers);

    /// <summary>
    /// Log game completion
    /// </summary>
    Task LogGameCompletedAsync(GameRoom gameRoom, string reason, Player? winner = null);

    /// <summary>
    /// Log game cancellation
    /// </summary>
    Task LogGameCancelledAsync(GameRoom gameRoom, Player cancelledBy);

    /// <summary>
    /// Log turn timeout
    /// </summary>
    Task LogTurnTimeoutAsync(string gameCode, Player player, string phase);

    /// <summary>
    /// Log turn reorganization due to disconnection
    /// </summary>
    Task LogTurnReorganizedAsync(string gameCode, Player previousPlayer, Player newPlayer, string reason);

    /// <summary>
    /// Log game state at any point
    /// </summary>
    Task LogGameStateSnapshotAsync(GameRoom gameRoom, string reason = "");

    /// <summary>
    /// Get logs for a specific game
    /// </summary>
    Task<List<GameLogEvent>> GetGameLogsAsync(string gameCode, DateTime? fromTime = null, DateTime? toTime = null);

    /// <summary>
    /// Get recent logs across all games
    /// </summary>
    Task<List<GameLogEvent>> GetRecentLogsAsync(int count = 100, string? eventType = null);

    /// <summary>
    /// Export logs to file
    /// </summary>
    Task<string> ExportLogsAsync(string gameCode, string format = "json");
}
