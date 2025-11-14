using Microsoft.AspNetCore.Mvc;
using Rock_Rivals_BackEnd.Models.DTOs;
using Rock_Rivals_BackEnd.Services.Interfaces;
using System.Data;

namespace Rock_Rivals_BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
public class GameController : ControllerBase
{
    private readonly IGameService _gameService;
    private readonly IPlayerService _playerService;
    private readonly IValidationService _validationService;
    private readonly IRockRivalsService _rockRivalsService;
    private readonly IQuestionService _questionService;
    private readonly IConfiguration _configuration;

    public GameController(IGameService gameService, IPlayerService playerService, IValidationService validationService, IRockRivalsService rockRivalsService, IQuestionService questionService, IConfiguration configuration)
    {
        _gameService = gameService;
        _playerService = playerService;
        _validationService = validationService;
        _rockRivalsService = rockRivalsService;
        _questionService = questionService;
        _configuration = configuration;
    }

    private string GetImageUrl(string? imageFileName)
    {
        if (string.IsNullOrEmpty(imageFileName))
            return string.Empty;
        
        return $"https://www.rockrivals.app{imageFileName}";
    }

    [HttpPost("create")]
    public async Task<ActionResult<GameRoomDto>> CreateGame(CreateGameRequest request)
    {
        try
        {
            // Generate a unique creator ID
            var creatorId = Guid.NewGuid().ToString();
            
            // Create game using RockRivalsService
            var gameId = await _rockRivalsService.CreateGameAsync(creatorId, request.GameName, request.CreatorName, request.MaxPlayers);
            
            if (gameId == 0)
            {
                return BadRequest(new { error = "Failed to create game" });
            }

            // Create the creator player (join order 0 for creator)
            var playerId = await _rockRivalsService.CreatePlayerAsync(gameId, request.CreatorName, creatorId, true, 0);
            
            if (playerId == 0)
            {
                return BadRequest(new { error = "Failed to create creator player" });
            }

            // Get the created game data
            var gameData = await _rockRivalsService.GetGameByIdAsync(gameId);
            var playersData = await _rockRivalsService.GetPlayersByGameIdAsync(gameId);
            
            if (gameData.Rows.Count == 0)
            {
                return BadRequest(new { error = "Game not found after creation" });
            }

            // Map to GameRoomDto
            var gameRoomDto = MapDataTableToGameRoomDto(gameData.Rows[0], playersData);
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
            // Get the authenticated user ID and name from the JWT token
            var userId = User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var creatorName = User?.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value ?? 
                             User?.FindFirst("display_name")?.Value ?? 
                             User?.FindFirst("name")?.Value ?? 
                             "Unknown User";
            
            var gameRoom = await _gameService.CreateGameWithCategoriesAsync(creatorName, request.CategoryIds, request.GameName, request.MaxPlayers, request.IsPublic, userId);
            var gameRoomDto = await MapToGameRoomDtoAsync(gameRoom);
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

            var gameRoomDto = await MapToGameRoomDtoAsync(gameRoom);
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
    public async Task<ActionResult> StartGame(string gameCode, [FromBody] StartGameRequest request)
    {
        try
        {
            // Validate the request using the same validation as the hub
            var validation = _validationService.ValidateGameStart(gameCode, request.CreatorId);
            if (!validation.IsValid)
            {
                return BadRequest(new { error = $"Cannot start game: {validation.ErrorMessage}" });
            }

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

    private async Task<GameRoomDto> MapToGameRoomDtoAsync(Rock_Rivals_BackEnd.Models.Game.GameRoom gameRoom)
    {
        var categoryDtos = new List<CategoryDto>();
        
        // Fetch full category objects for each selected category ID
        foreach (var categoryId in gameRoom.SelectedCategories)
        {
            var category = await _questionService.GetCategoryByIdAsync(categoryId);
            if (category != null)
            {
                var questions = await _questionService.GetQuestionsByCategoryAsync(categoryId);
                categoryDtos.Add(new CategoryDto
                {
                    Id = category.Id,
                    Name = category.Name,
                    Description = category.Description,
                    QuestionCount = questions.Count,
                    ImageFileName = category.Image,
                    ImageUrl = GetImageUrl(category.Image)
                });
            }
        }

        return new GameRoomDto
        {
            Code = gameRoom.Code,
            Name = gameRoom.Name,
            CreatorId = gameRoom.CreatorId,
            Players = gameRoom.Players.Select(MapToPlayerDto).ToList(),
            Status = gameRoom.Status,
            SelectedCategories = categoryDtos,
            CurrentTurn = gameRoom.CurrentTurn,
            CreatedAt = gameRoom.CreatedAt,
            CurrentPlayerId = gameRoom.GameState.CurrentPlayerId,
            CurrentPhase = gameRoom.GameState.CurrentPhase ?? Enums.TurnPhase.SelectingQuestion, // Default to SelectingQuestion if null
            MaxPlayers = gameRoom.MaxPlayers,
            IsPublic = gameRoom.IsPublic
        };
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
            SelectedCategories = new List<CategoryDto>(), // Empty for backward compatibility
            CurrentTurn = gameRoom.CurrentTurn,
            CreatedAt = gameRoom.CreatedAt,
            CurrentPlayerId = gameRoom.GameState.CurrentPlayerId,
            CurrentPhase = gameRoom.GameState.CurrentPhase ?? Enums.TurnPhase.SelectingQuestion, // Default to SelectingQuestion if null
            MaxPlayers = gameRoom.MaxPlayers,
            IsPublic = gameRoom.IsPublic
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

    private static GameRoomDto MapDataTableToGameRoomDto(DataRow gameRow, DataTable playersData)
    {
        var players = new List<PlayerDto>();
        
        foreach (DataRow playerRow in playersData.Rows)
        {
            players.Add(new PlayerDto
            {
                Id = playerRow["player_id"]?.ToString() ?? "",
                Name = playerRow["player_name"]?.ToString() ?? "",
                Score = Convert.ToInt32(playerRow["points"] ?? 0),
                IsCreator = Convert.ToInt32(playerRow["is_current_turn"] ?? 0) == 1,
                JoinOrder = Convert.ToInt32(playerRow["join_order"] ?? 0),
                Status = (Rock_Rivals_BackEnd.Enums.PlayerStatus)(Convert.ToInt32(playerRow["player_status"] ?? 1))
            });
        }

        return new GameRoomDto
        {
            Code = gameRow["code"]?.ToString() ?? "",
            Name = gameRow["title"]?.ToString() ?? "",
            CreatorId = gameRow["creator_player_id"]?.ToString() ?? "",
            Players = players,
            Status = (Rock_Rivals_BackEnd.Enums.GameStatus)(Convert.ToInt32(gameRow["current_state"] ?? 1)),
            SelectedCategories = new List<CategoryDto>(), // Will be populated when categories are added
            CurrentTurn = 0,
            CreatedAt = Convert.ToDateTime(gameRow["entry_date"] ?? DateTime.Now),
            CurrentPlayerId = players.FirstOrDefault(p => p.IsCreator)?.Id,
            CurrentPhase = Rock_Rivals_BackEnd.Enums.TurnPhase.SelectingQuestion,
            MaxPlayers = Convert.ToInt32(gameRow["total_no_of_players"] ?? 4),
            IsPublic = Convert.ToInt32(gameRow["type"] ?? 1) == 1
        };
    }
} 