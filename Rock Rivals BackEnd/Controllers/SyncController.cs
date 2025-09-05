using Microsoft.AspNetCore.Mvc;
using Rock_Rivals_BackEnd.Services.Interfaces;
using Hangfire;

namespace Rock_Rivals_BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SyncController : ControllerBase
{
    private readonly ICacheToDatabaseSyncService _syncService;
    private readonly ILogger<SyncController> _logger;

    public SyncController(ICacheToDatabaseSyncService syncService, ILogger<SyncController> logger)
    {
        _syncService = syncService;
        _logger = logger;
    }

    [HttpPost("sync-all")]
    public async Task<ActionResult> SyncAllGames()
    {
        try
        {
            _logger.LogInformation("Manual sync of all games triggered");
            await _syncService.SyncAllGameDataAsync();
            return Ok(new { message = "Sync completed successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during manual sync");
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("sync-game/{gameCode}")]
    public async Task<ActionResult> SyncGame(string gameCode)
    {
        try
        {
            _logger.LogInformation($"Manual sync of game {gameCode} triggered");
            await _syncService.SyncGameRoomAsync(gameCode);
            return Ok(new { message = $"Game {gameCode} synced successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error syncing game {gameCode}");
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("cleanup-completed")]
    public async Task<ActionResult> CleanupCompletedGames()
    {
        try
        {
            _logger.LogInformation("Manual cleanup of completed games triggered");
            await _syncService.CleanupCompletedGamesAsync();
            return Ok(new { message = "Cleanup completed successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during cleanup");
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("trigger-sync")]
    public ActionResult TriggerSync()
    {
        try
        {
            BackgroundJob.Enqueue(() => _syncService.SyncAllGameDataAsync());
            return Ok(new { message = "Sync job queued for immediate execution" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error queuing sync job");
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("status")]
    public ActionResult GetSyncStatus()
    {
        try
        {
            return Ok(new
            {
                message = "Sync service is running",
                note = "Sync runs automatically every 3 seconds and can be triggered manually via API endpoints"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting sync status");
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("status/{gameCode}")]
    public ActionResult GetGameSyncStatus(string gameCode)
    {
        try
        {
            var syncStatus = _syncService.GetSyncStatus(gameCode);
            return Ok(new
            {
                gameCode = syncStatus.GameCode,
                gameSynced = syncStatus.GameSynced,
                playersSynced = syncStatus.PlayersSynced,
                questionsSynced = syncStatus.QuestionsSynced,
                gameStateSynced = syncStatus.GameStateSynced,
                lastGameSync = syncStatus.LastGameSync,
                lastPlayersSync = syncStatus.LastPlayersSync,
                lastQuestionsSync = syncStatus.LastQuestionsSync,
                lastGameStateSync = syncStatus.LastGameStateSync,
                createdAt = syncStatus.CreatedAt
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error getting sync status for game {gameCode}");
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("handle-change/{gameCode}")]
    public async Task<ActionResult> HandleDataChange(string gameCode, [FromBody] string changeType)
    {
        try
        {
            _logger.LogInformation($"Handling data change for game {gameCode}: {changeType}");
            await _syncService.HandleDataChangeAsync(gameCode, changeType);
            return Ok(new { message = $"Data change handled for game {gameCode}: {changeType}" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error handling data change for game {gameCode}: {changeType}");
            return BadRequest(new { error = ex.Message });
        }
    }
}
