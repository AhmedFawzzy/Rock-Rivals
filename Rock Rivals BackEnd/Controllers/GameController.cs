using Microsoft.AspNetCore.Mvc;
using Rock_Rivals_BackEnd.Models.DTOs;
using Rock_Rivals_BackEnd.Services.Interfaces;

namespace Rock_Rivals_BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
public class GameController : ControllerBase
{
    private readonly IGameService _gameService;
    private readonly IPlayerService _playerService;

    public GameController(IGameService gameService, IPlayerService playerService)
    {
        _gameService = gameService;
        _playerService = playerService;
    }

    [HttpPost("create")]
    public async Task<ActionResult<GameRoomDto>> CreateGame(CreateGameRequest request)
    {
        try
        {
            var gameRoom = await _gameService.CreateGameAsync(request.CreatorName, request.GameName);
            var gameRoomDto = MapToGameRoomDto(gameRoom);
            return Ok(gameRoomDto);
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("create-with-categories")]
    public async Task<ActionResult<GameRoomDto>> CreateGameWithCategories(CreateGameWithCategoriesRequest request)
    {
        try
        {
            var gameRoom = await _gameService.CreateGameWithCategoriesAsync(request.CreatorName, request.CategoryIds, request.GameName);
            var gameRoomDto = MapToGameRoomDto(gameRoom);
            return Ok(gameRoomDto);
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("{gameCode}/join")]
    public async Task<ActionResult<PlayerDto>> JoinGame(string gameCode, JoinGameRequest request)
    {
        try
        {
            var gameRoom = await _gameService.JoinGameAsync(gameCode, request.PlayerName);
            if (gameRoom == null)
            {
                return BadRequest(new { error = "Could not join game. Game may be full or already started." });
            }

            var newPlayer = gameRoom.Players.Last();
            var playerDto = MapToPlayerDto(newPlayer);
            return Ok(playerDto);
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("{gameCode}")]
    public async Task<ActionResult<GameRoomDto>> GetGameStatus(string gameCode)
    {
        try
        {
            var gameRoom = await _gameService.GetGameStatusAsync(gameCode);
            if (gameRoom == null)
            {
                return NotFound(new { error = "Game not found" });
            }

            var gameRoomDto = MapToGameRoomDto(gameRoom);
            return Ok(gameRoomDto);
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("{gameCode}/categories")]
    public async Task<ActionResult> SelectCategories(string gameCode, SelectCategoriesRequest request)
    {
        try
        {
            var success = await _gameService.SelectCategoriesAsync(gameCode, request.CategoryIds);
            if (!success)
            {
                return BadRequest(new { error = "Invalid category selection" });
            }

            return Ok(new { message = "Categories selected successfully" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("{gameCode}/start")]
    public async Task<ActionResult> StartGame(string gameCode)
    {
        try
        {
            var success = await _gameService.StartGameAsync(gameCode);
            if (!success)
            {
                return BadRequest(new { error = "Cannot start game. Check requirements." });
            }

            return Ok(new { message = "Game started successfully" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpDelete("{gameCode}/players/{playerId}")]
    public async Task<ActionResult> LeaveGame(string gameCode, string playerId)
    {
        try
        {
            var success = await _gameService.LeaveGameAsync(gameCode, playerId);
            if (!success)
            {
                return BadRequest(new { error = "Could not leave game" });
            }

            return Ok(new { message = "Left game successfully" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    private static GameRoomDto MapToGameRoomDto(Rock_Rivals_BackEnd.Models.Game.GameRoom gameRoom)
    {
        return new GameRoomDto
        {
            Code = gameRoom.Code,
            Name = gameRoom.Name,
            CreatorId = gameRoom.CreatorId,
            Players = gameRoom.Players.Select(MapToPlayerDto).ToList(),
            Status = gameRoom.Status,
            SelectedCategories = gameRoom.SelectedCategories,
            CurrentTurn = gameRoom.CurrentTurn,
            CreatedAt = gameRoom.CreatedAt,
            CurrentPlayerId = gameRoom.GameState.CurrentPlayerId,
            CurrentPhase = gameRoom.GameState.CurrentPhase
        };
    }

    private static PlayerDto MapToPlayerDto(Rock_Rivals_BackEnd.Models.Game.Player player)
    {
        return new PlayerDto
        {
            Id = player.Id,
            Name = player.Name,
            Score = player.Score,
            IsCreator = player.IsCreator,
            JoinOrder = player.JoinOrder,
            Status = player.Status
        };
    }
} 