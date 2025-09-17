using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Rock_Rivals_BackEnd.Models.Logging;
using Rock_Rivals_BackEnd.Services.Interfaces;

namespace Rock_Rivals_BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize] // Protect log endpoints
public class GameLogsController : ControllerBase
{
    private readonly IGameStateLogger _gameStateLogger;
    private readonly ILogger<GameLogsController> _logger;

    public GameLogsController(IGameStateLogger gameStateLogger, ILogger<GameLogsController> logger)
    {
        _gameStateLogger = gameStateLogger;
        _logger = logger;
    }

    /// <summary>
    /// Get logs for a specific game
    /// </summary>
    [HttpGet("game/{gameCode}")]
    public async Task<ActionResult<List<GameLogEvent>>> GetGameLogs(
        string gameCode,
        [FromQuery] DateTime? fromTime = null,
        [FromQuery] DateTime? toTime = null)
    {
        try
        {
            var logs = await _gameStateLogger.GetGameLogsAsync(gameCode, fromTime, toTime);
            return Ok(logs);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving logs for game {GameCode}", gameCode);
            return StatusCode(500, new { message = "Error retrieving game logs" });
        }
    }

    /// <summary>
    /// Get recent logs across all games
    /// </summary>
    [HttpGet("recent")]
    public async Task<ActionResult<List<GameLogEvent>>> GetRecentLogs(
        [FromQuery] int count = 100,
        [FromQuery] string? eventType = null)
    {
        try
        {
            var logs = await _gameStateLogger.GetRecentLogsAsync(count, eventType);
            return Ok(logs);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving recent logs");
            return StatusCode(500, new { message = "Error retrieving recent logs" });
        }
    }

    /// <summary>
    /// Get logs for a specific event type
    /// </summary>
    [HttpGet("events/{eventType}")]
    public async Task<ActionResult<List<GameLogEvent>>> GetEventTypeLogs(
        string eventType,
        [FromQuery] int count = 50)
    {
        try
        {
            var logs = await _gameStateLogger.GetRecentLogsAsync(count, eventType);
            return Ok(logs);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving logs for event type {EventType}", eventType);
            return StatusCode(500, new { message = "Error retrieving event logs" });
        }
    }

    /// <summary>
    /// Export game logs to file
    /// </summary>
    [HttpPost("game/{gameCode}/export")]
    public async Task<ActionResult> ExportGameLogs(
        string gameCode,
        [FromQuery] string format = "json")
    {
        try
        {
            var filePath = await _gameStateLogger.ExportLogsAsync(gameCode, format);
            var fileName = Path.GetFileName(filePath);
            
            var fileBytes = await System.IO.File.ReadAllBytesAsync(filePath);
            var contentType = format.ToLower() switch
            {
                "json" => "application/json",
                _ => "application/octet-stream"
            };

            return File(fileBytes, contentType, fileName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exporting logs for game {GameCode}", gameCode);
            return StatusCode(500, new { message = "Error exporting game logs" });
        }
    }

    /// <summary>
    /// Get game log statistics
    /// </summary>
    [HttpGet("game/{gameCode}/stats")]
    public async Task<ActionResult> GetGameLogStats(string gameCode)
    {
        try
        {
            var logs = await _gameStateLogger.GetGameLogsAsync(gameCode);
            
            if (!logs.Any())
            {
                return NotFound(new { message = "No logs found for this game" });
            }

            var stats = new
            {
                GameCode = gameCode,
                TotalEvents = logs.Count,
                GameDuration = logs.LastOrDefault()?.GameDuration,
                FirstEvent = logs.First().Timestamp,
                LastEvent = logs.Last().Timestamp,
                EventTypes = logs.GroupBy(l => l.EventType)
                    .Select(g => new { EventType = g.Key, Count = g.Count() })
                    .OrderByDescending(x => x.Count)
                    .ToList(),
                PlayerJoins = logs.Count(l => l.EventType == "PlayerJoined"),
                PlayerLeaves = logs.Count(l => l.EventType == "PlayerLeft"),
                QuestionsAnswered = logs.Count(l => l.EventType == "QuestionCompleted"),
                GameStatus = logs.LastOrDefault()?.GameStatus,
                MaxPlayers = logs.Max(l => l.PlayerCount),
                UniqueEvents = logs.Select(l => l.EventType).Distinct().Count()
            };

            return Ok(stats);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting log statistics for game {GameCode}", gameCode);
            return StatusCode(500, new { message = "Error retrieving game statistics" });
        }
    }

    /// <summary>
    /// Get overall logging statistics
    /// </summary>
    [HttpGet("stats")]
    public async Task<ActionResult> GetOverallLogStats()
    {
        try
        {
            var recentLogs = await _gameStateLogger.GetRecentLogsAsync(1000);
            
            var stats = new
            {
                TotalRecentEvents = recentLogs.Count,
                UniqueGames = recentLogs.Select(l => l.GameCode).Distinct().Count(),
                EventTypes = recentLogs.GroupBy(l => l.EventType)
                    .Select(g => new { EventType = g.Key, Count = g.Count() })
                    .OrderByDescending(x => x.Count)
                    .ToList(),
                RecentGameStatuses = recentLogs.GroupBy(l => l.GameStatus)
                    .Select(g => new { Status = g.Key.ToString(), Count = g.Count() })
                    .ToList(),
                LastHourEvents = recentLogs.Count(l => l.Timestamp > DateTime.UtcNow.AddHours(-1)),
                Last24HourEvents = recentLogs.Count(l => l.Timestamp > DateTime.UtcNow.AddDays(-1)),
                AveragePlayersPerGame = recentLogs.Where(l => l.PlayerCount > 0)
                    .GroupBy(l => l.GameCode)
                    .Average(g => g.Max(l => l.PlayerCount))
            };

            return Ok(stats);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting overall log statistics");
            return StatusCode(500, new { message = "Error retrieving statistics" });
        }
    }

    /// <summary>
    /// Log a custom event (for debugging/testing)
    /// </summary>
    [HttpPost("custom")]
    public async Task<ActionResult> LogCustomEvent([FromBody] CustomLogRequest request)
    {
        try
        {
            await _gameStateLogger.LogGameEventAsync(request.GameCode, request.EventType, request.EventData, request.Metadata);
            return Ok(new { message = "Custom event logged successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging custom event");
            return StatusCode(500, new { message = "Error logging custom event" });
        }
    }
}

public class CustomLogRequest
{
    public string GameCode { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public object? EventData { get; set; }
    public Dictionary<string, object>? Metadata { get; set; }
}
