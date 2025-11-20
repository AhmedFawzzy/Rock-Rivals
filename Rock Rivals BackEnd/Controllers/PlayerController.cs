using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Rock_Rivals_BackEnd.Services.Interfaces;
using System.Data;

namespace Rock_Rivals_BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PlayerController : ControllerBase
{
    private readonly IRockRivalsService _rockRivalsService;
    private readonly ILogger<PlayerController> _logger;

    public PlayerController(IRockRivalsService rockRivalsService, ILogger<PlayerController> logger)
    {
        _rockRivalsService = rockRivalsService;
        _logger = logger;
    }

    [HttpGet("check-active-game/{playerId}")]
    public async Task<IActionResult> CheckPlayerActiveGame(string playerId)
    {
        try
        {
            if (string.IsNullOrEmpty(playerId))
            {
                return BadRequest(new { message = "Player ID is required" });
            }

            var result = await _rockRivalsService.CheckPlayerActiveGameAsync(playerId);
            
            if (result.Rows.Count == 0)
            {
                return Ok(new 
                { 
                    hasActiveGame = false, 
                    message = "Player is not in any active game" 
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

            return Ok(activeGame);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking player active game for player {PlayerId}", playerId);
            return StatusCode(500, new { message = "Internal server error" });
        }
    }

    [HttpGet("reconnect/{playerId}")]
    public async Task<IActionResult> ReconnectPlayer(string playerId)
    {
        try
        {
            if (string.IsNullOrEmpty(playerId))
            {
                return BadRequest(new { message = "Player ID is required" });
            }

            // First check if player has an active game
            var activeGameResult = await _rockRivalsService.CheckPlayerActiveGameAsync(playerId);
            
            if (activeGameResult.Rows.Count == 0)
            {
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

            return Ok(reconnectInfo);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error reconnecting player {PlayerId}", playerId);
            return StatusCode(500, new { message = "Internal server error" });
        }
    }

    [HttpGet("check-current-user-active-game")]
    [Authorize]
    public async Task<IActionResult> CheckCurrentUserActiveGame()
    {
        try
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(new { message = "User not authenticated" });
            }

            var result = await _rockRivalsService.CheckPlayerActiveGameAsync(userId);
            
            if (result.Rows.Count == 0)
            {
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

            return Ok(activeGame);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking current user active game");
            return StatusCode(500, new { message = "Internal server error" });
        }
    }

    [HttpGet("reconnect-current-user")]
    [Authorize]
    public async Task<IActionResult> ReconnectCurrentUser()
    {
        try
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(new { message = "User not authenticated" });
            }

            // First check if user has an active game
            var activeGameResult = await _rockRivalsService.CheckPlayerActiveGameAsync(userId);
            
            if (activeGameResult.Rows.Count == 0)
            {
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

            return Ok(reconnectInfo);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error reconnecting current user");
            return StatusCode(500, new { message = "Internal server error" });
        }
    }
}
