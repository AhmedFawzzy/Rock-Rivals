using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Rock_Rivals_BackEnd.Services.Interfaces;
using Rock_Rivals_BackEnd.Extensions;
using System.Data;
using System.Diagnostics;
using Rock_Rivals_BackEnd.Data;

namespace Rock_Rivals_BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PlayerController : ControllerBase
{
    private readonly IRockRivalsService _rockRivalsService;
    private readonly ILogger<PlayerController> _logger;
    private readonly IApplicationLogger? _appLogger;
    private readonly IGameRehydrationService _rehydrationService;
    private readonly InMemoryStorage _storage;

    public PlayerController(
        IRockRivalsService rockRivalsService, 
        ILogger<PlayerController> logger, 
        IGameRehydrationService rehydrationService,
        InMemoryStorage storage,
        IApplicationLogger? appLogger = null)
    {
        _rockRivalsService = rockRivalsService;
        _logger = logger;
        _appLogger = appLogger;
        _rehydrationService = rehydrationService;
        _storage = storage;
    }

    [HttpGet("check-active-game")]
    [Authorize]
    public async Task<IActionResult> CheckPlayerActiveGame()
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("PlayerController", nameof(PlayerController), nameof(CheckPlayerActiveGame), null, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            // Get player ID from JWT token
            var playerId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            
            if (string.IsNullOrEmpty(playerId))
            {
                _appLogger?.LogBranchDecision("PlayerController", "UserAuthenticated", "No", null, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("PlayerController", nameof(PlayerController), nameof(CheckPlayerActiveGame), new { error = "User not authenticated" }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return Unauthorized(new { message = "User not authenticated" });
            }

            var result = await _rockRivalsService.CheckPlayerActiveGameAsync(playerId);
            
            if (result.Rows.Count == 0)
            {
                _appLogger?.LogBranchDecision("PlayerController", "ActiveGameFound", "NotFound", new { playerId }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("PlayerController", nameof(PlayerController), nameof(CheckPlayerActiveGame), new { hasActiveGame = false }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return Ok(new 
                { 
                    hasActiveGame = false, 
                    message = "Player is not in any active game" 
                });
            }

            var gameData = result.Rows[0];
            var gameCode = gameData["game_code"]?.ToString();
            
            // Check if game exists in memory, re-hydrate if necessary
            bool gameInMemory = !string.IsNullOrEmpty(gameCode) && _storage.GetGameRoom(gameCode) != null;
            bool rehydrated = false;
            
            if (!gameInMemory && !string.IsNullOrEmpty(gameCode))
            {
                _logger.LogInformation($"Game {gameCode} exists in DB but not in memory. Attempting re-hydration...");
                _appLogger?.LogBranchDecision("PlayerController", "GameInMemory", "No", new { gameCode }, correlationId);
                
                var rehydratedGame = await _rehydrationService.RehydrateGameAsync(gameCode);
                
                if (rehydratedGame != null)
                {
                    gameInMemory = true;
                    rehydrated = true;
                    _logger.LogInformation($"Successfully re-hydrated game {gameCode} with {rehydratedGame.Players.Count} players");
                    _appLogger?.LogStateChange("PlayerController", "GameRehydrated", null, new { gameCode, playerCount = rehydratedGame.Players.Count }, correlationId);
                }
else
                {
                    _logger.LogWarning($"Failed to re-hydrate game {gameCode}");
                    _appLogger?.LogBranchDecision("PlayerController", "RehydrationSuccess", "Failed", new { gameCode }, correlationId);
                }
            }
            
            var activeGame = new
            {
                hasActiveGame = true,
                gameInMemory = gameInMemory,
                rehydrated = rehydrated,
                gameId = Convert.ToInt32(gameData["game_id"]),
                gameCode = gameCode,
                gameTitle = gameData["game_title"]?.ToString(),
                gameStatus = Convert.ToInt32(gameData["game_status"]),
                isActive = Convert.ToBoolean(gameData["is_active"]),
                isCompleted = Convert.ToBoolean(gameData["is_completed"]),
                startedAt = gameData["started_at"] as DateTime?,
                completedAt = gameData["completed_at"] as DateTime?,
                player = new
                {
                    playerRecordId = Convert.ToInt32(gameData["player_record_id"]),
                    playerId = gameData["player_id"]?.ToString(),
                    playerName = gameData["player_name"]?.ToString(),
                    joinOrder = Convert.ToInt32(gameData["join_order"]),
                    playerStatus = Convert.ToInt32(gameData["player_status"]),
                    points = Convert.ToInt32(gameData["points"]),
                    questionsAnswered = Convert.ToInt32(gameData["questions_answered"]),
                    correctAnswers = Convert.ToInt32(gameData["correct_answers"]),
                    isCurrentTurn = Convert.ToBoolean(gameData["is_current_turn"]),
                    joinedDate = gameData["joined_date_utc"] as DateTime?,
                    leftDate = gameData["left_date_utc"] as DateTime?
                }
            };

            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("PlayerController", nameof(PlayerController), nameof(CheckPlayerActiveGame), new { hasActiveGame = true, gameCode = activeGame.gameCode, gameInMemory, rehydrated }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return Ok(activeGame);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error checking player active game");
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("PlayerController", $"Exception in {nameof(CheckPlayerActiveGame)}", ex, null, correlationId);
            }
            return StatusCode(500, new { message = "Internal server error" });
        }
    }

    [HttpGet("close-game")]
    [Authorize]
    public async Task<IActionResult> CloseGame([FromQuery] string gameCode)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("PlayerController", nameof(PlayerController), nameof(CloseGame), new Dictionary<string, object?> { ["gameCode"] = gameCode }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            // Get player ID from JWT token
            var playerId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            
            if (string.IsNullOrEmpty(playerId))
            {
                _appLogger?.LogBranchDecision("PlayerController", "UserAuthenticated", "No", null, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("PlayerController", nameof(PlayerController), nameof(CloseGame), new { error = "User not authenticated" }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return Unauthorized(new { message = "User not authenticated" });
            }

            if (string.IsNullOrEmpty(gameCode))
            {
                _appLogger?.LogBranchDecision("PlayerController", "GameCodeValidation", "Empty", new { playerId }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("PlayerController", nameof(PlayerController), nameof(CloseGame), new { error = "Game code is required" }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return BadRequest(new { message = "Game code is required" });
            }

            // Call leave game with player status 2 (Left)
            var result = await _rockRivalsService.LeaveGamePlayerAsync(gameCode, playerId, 4);
            
            if (!result)
            {
                _appLogger?.LogBranchDecision("PlayerController", "LeaveGameResult", "Failed", new { playerId, gameCode }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("PlayerController", nameof(PlayerController), nameof(CloseGame), new { success = false }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return BadRequest(new { message = "Failed to leave game. Player may not be in this game." });
            }

            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("PlayerController", nameof(PlayerController), nameof(CloseGame), new { success = true, gameCode }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return Ok(new 
            { 
                success = true,
                message = $"Successfully left game {gameCode}" 
            });
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error closing game for player");
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("PlayerController", $"Exception in {nameof(CloseGame)}", ex, new Dictionary<string, object?> { ["gameCode"] = gameCode }, correlationId);
            }
            return StatusCode(500, new { message = "Internal server error" });
        }
    }

    [HttpGet("reconnect/{playerId}")]
    public async Task<IActionResult> ReconnectPlayer(string playerId)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("PlayerController", nameof(PlayerController), nameof(ReconnectPlayer), new Dictionary<string, object?> { ["playerId"] = playerId }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            if (string.IsNullOrEmpty(playerId))
            {
                _appLogger?.LogBranchDecision("PlayerController", "PlayerIdValidation", "Empty", new { playerId }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("PlayerController", nameof(PlayerController), nameof(ReconnectPlayer), new { error = "Player ID is required" }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return BadRequest(new { message = "Player ID is required" });
            }

            // First check if player has an active game
            var activeGameResult = await _rockRivalsService.CheckPlayerActiveGameAsync(playerId);
            
            if (activeGameResult.Rows.Count == 0)
            {
                _appLogger?.LogBranchDecision("PlayerController", "ActiveGameFound", "NotFound", new { playerId }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("PlayerController", nameof(PlayerController), nameof(ReconnectPlayer), new { canReconnect = false }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return NotFound(new 
                { 
                    message = "Player is not in any active game",
                    canReconnect = false
                });
            }

            var gameData = activeGameResult.Rows[0];
            var gameCode = gameData["game_code"]?.ToString();
            var gameId = Convert.ToInt32(gameData["game_id"]);

            // Return reconnection information
            var reconnectInfo = new
            {
                canReconnect = true,
                gameId = gameId,
                gameCode = gameCode,
                gameTitle = gameData["game_title"]?.ToString(),
                gameStatus = Convert.ToInt32(gameData["game_status"]),
                player = new
                {
                    playerId = gameData["player_id"]?.ToString(),
                    playerName = gameData["player_name"]?.ToString(),
                    points = Convert.ToInt32(gameData["points"]),
                    isCurrentTurn = Convert.ToBoolean(gameData["is_current_turn"])
                },
                message = $"Player can reconnect to game {gameCode}"
            };

            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("PlayerController", nameof(PlayerController), nameof(ReconnectPlayer), new { canReconnect = true, gameCode }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return Ok(reconnectInfo);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error reconnecting player {PlayerId}", playerId);
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("PlayerController", $"Exception in {nameof(ReconnectPlayer)}", ex, new Dictionary<string, object?> { ["playerId"] = playerId }, correlationId);
            }
            return StatusCode(500, new { message = "Internal server error" });
        }
    }

    [HttpGet("check-current-user-active-game")]
    [Authorize]
    public async Task<IActionResult> CheckCurrentUserActiveGame()
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("PlayerController", nameof(PlayerController), nameof(CheckCurrentUserActiveGame), null, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                _appLogger?.LogBranchDecision("PlayerController", "UserAuthenticated", "No", null, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("PlayerController", nameof(PlayerController), nameof(CheckCurrentUserActiveGame), new { error = "User not authenticated" }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return Unauthorized(new { message = "User not authenticated" });
            }

            var result = await _rockRivalsService.CheckPlayerActiveGameAsync(userId);
            
            if (result.Rows.Count == 0)
            {
                _appLogger?.LogBranchDecision("PlayerController", "ActiveGameFound", "NotFound", new { userId }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("PlayerController", nameof(PlayerController), nameof(CheckCurrentUserActiveGame), new { hasActiveGame = false }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return Ok(new 
                { 
                    hasActiveGame = false, 
                    message = "User is not in any active game" 
                });
            }

            var gameData = result.Rows[0];
            var activeGame = new
            {
                hasActiveGame = true,
                gameId = Convert.ToInt32(gameData["game_id"]),
                gameCode = gameData["game_code"]?.ToString(),
                gameTitle = gameData["game_title"]?.ToString(),
                gameStatus = Convert.ToInt32(gameData["game_status"]),
                isActive = Convert.ToBoolean(gameData["is_active"]),
                isCompleted = Convert.ToBoolean(gameData["is_completed"]),
                startedAt = gameData["started_at"] as DateTime?,
                completedAt = gameData["completed_at"] as DateTime?,
                player = new
                {
                    playerRecordId = Convert.ToInt32(gameData["player_record_id"]),
                    playerId = gameData["player_id"]?.ToString(),
                    playerName = gameData["player_name"]?.ToString(),
                    joinOrder = Convert.ToInt32(gameData["join_order"]),
                    playerStatus = Convert.ToInt32(gameData["player_status"]),
                    points = Convert.ToInt32(gameData["points"]),
                    questionsAnswered = Convert.ToInt32(gameData["questions_answered"]),
                    correctAnswers = Convert.ToInt32(gameData["correct_answers"]),
                    isCurrentTurn = Convert.ToBoolean(gameData["is_current_turn"]),
                    joinedDate = gameData["joined_date_utc"] as DateTime?,
                    leftDate = gameData["left_date_utc"] as DateTime?
                }
            };

            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("PlayerController", nameof(PlayerController), nameof(CheckCurrentUserActiveGame), new { hasActiveGame = true, gameCode = activeGame.gameCode }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return Ok(activeGame);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error checking current user active game");
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("PlayerController", $"Exception in {nameof(CheckCurrentUserActiveGame)}", ex, null, correlationId);
            }
            return StatusCode(500, new { message = "Internal server error" });
        }
    }

    [HttpGet("reconnect-current-user")]
    [Authorize]
    public async Task<IActionResult> ReconnectCurrentUser()
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("PlayerController", nameof(PlayerController), nameof(ReconnectCurrentUser), null, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                _appLogger?.LogBranchDecision("PlayerController", "UserAuthenticated", "No", null, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("PlayerController", nameof(PlayerController), nameof(ReconnectCurrentUser), new { error = "User not authenticated" }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return Unauthorized(new { message = "User not authenticated" });
            }

            // First check if user has an active game
            var activeGameResult = await _rockRivalsService.CheckPlayerActiveGameAsync(userId);
            
            if (activeGameResult.Rows.Count == 0)
            {
                _appLogger?.LogBranchDecision("PlayerController", "ActiveGameFound", "NotFound", new { userId }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("PlayerController", nameof(PlayerController), nameof(ReconnectCurrentUser), new { canReconnect = false }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return NotFound(new 
                { 
                    message = "User is not in any active game",
                    canReconnect = false
                });
            }

            var gameData = activeGameResult.Rows[0];
            var gameCode = gameData["game_code"]?.ToString();
            var gameId = Convert.ToInt32(gameData["game_id"]);

            // Return reconnection information
            var reconnectInfo = new
            {
                canReconnect = true,
                gameId = gameId,
                gameCode = gameCode,
                gameTitle = gameData["game_title"]?.ToString(),
                gameStatus = Convert.ToInt32(gameData["game_status"]),
                player = new
                {
                    playerId = gameData["player_id"]?.ToString(),
                    playerName = gameData["player_name"]?.ToString(),
                    points = Convert.ToInt32(gameData["points"]),
                    isCurrentTurn = Convert.ToBoolean(gameData["is_current_turn"])
                },
                message = $"User can reconnect to game {gameCode}"
            };

            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("PlayerController", nameof(PlayerController), nameof(ReconnectCurrentUser), new { canReconnect = true, gameCode }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return Ok(reconnectInfo);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error reconnecting current user");
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("PlayerController", $"Exception in {nameof(ReconnectCurrentUser)}", ex, null, correlationId);
            }
            return StatusCode(500, new { message = "Internal server error" });
        }
    }
}
