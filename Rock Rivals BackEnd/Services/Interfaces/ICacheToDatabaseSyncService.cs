using Rock_Rivals_BackEnd.Data;

namespace Rock_Rivals_BackEnd.Services.Interfaces;

public interface ICacheToDatabaseSyncService
{
    Task SyncAllGameDataAsync();
    Task SyncGameRoomAsync(string gameCode);
    Task SyncPlayerDataAsync(string gameCode);
    Task SyncQuestionUsageAsync(string gameCode);
    Task SyncGameStateAsync(string gameCode);
    Task SyncPlayerAnswersAsync(string gameCode);
    Task CleanupCompletedGamesAsync();
    Task HandleDataChangeAsync(string gameCode, string changeType);
    SyncStatus GetSyncStatus(string gameCode);
}
