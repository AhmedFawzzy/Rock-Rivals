using Microsoft.AspNetCore.Mvc;
using Rock_Rivals_BackEnd.Models.DTOs;
using Rock_Rivals_BackEnd.Services.Interfaces;
using Rock_Rivals_BackEnd.Extensions;
using System.Data;
using System.Diagnostics;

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
    private readonly IApplicationLogger? _appLogger;

    public GameController(IGameService gameService, IPlayerService playerService, IValidationService validationService, IRockRivalsService rockRivalsService, IQuestionService questionService, IConfiguration configuration, IApplicationLogger? appLogger = null)
    {
        _gameService = gameService;
        _playerService = playerService;
        _validationService = validationService;
        _rockRivalsService = rockRivalsService;
        _questionService = questionService;
        _configuration = configuration;
        _appLogger = appLogger;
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
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("GameController", nameof(GameController), nameof(CreateGame), request.ToParameters(), correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            // Generate a unique creator ID
            var creatorId = Guid.NewGuid().ToString();
            
            // Create game using RockRivalsService
            var gameId = await _rockRivalsService.CreateGameAsync(creatorId, request.GameName, request.CreatorName, request.MaxPlayers);
            
            if (gameId == 0)
            {
                _appLogger?.LogBranchDecision("GameController", "GameCreation", "Failed", new { creatorId }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("GameController", nameof(GameController), nameof(CreateGame), new { error = "Failed to create game" }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return BadRequest(new { error = "Failed to create game" });
            }

            // Create the creator player (join order 0 for creator)
            var playerId = await _rockRivalsService.CreatePlayerAsync(gameId, request.CreatorName, creatorId, true, 0);
            
            if (playerId == 0)
            {
                _appLogger?.LogBranchDecision("GameController", "PlayerCreation", "Failed", new { gameId }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("GameController", nameof(GameController), nameof(CreateGame), new { error = "Failed to create creator player" }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return BadRequest(new { error = "Failed to create creator player" });
            }

            // Get the created game data
            var gameData = await _rockRivalsService.GetGameByIdAsync(gameId);
            var playersData = await _rockRivalsService.GetPlayersByGameIdAsync(gameId);
            
            if (gameData.Rows.Count == 0)
            {
                _appLogger?.LogBranchDecision("GameController", "GameRetrieval", "NotFound", new { gameId }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("GameController", nameof(GameController), nameof(CreateGame), new { error = "Game not found after creation" }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return BadRequest(new { error = "Game not found after creation" });
            }

            // Map to GameRoomDto
            var gameRoomDto = MapDataTableToGameRoomDto(gameData.Rows[0], playersData);
            
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("GameController", nameof(GameController), nameof(CreateGame), new { gameCode = gameRoomDto.Code }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }
            
            return Ok(gameRoomDto);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("GameController", $"Exception in {nameof(CreateGame)}", ex, request.ToParameters(), correlationId);
            }
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("create-with-categories")]
    public async Task<ActionResult<GameRoomDto>> CreateGameWithCategories(CreateGameWithCategoriesRequest request)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("GameController", nameof(GameController), nameof(CreateGameWithCategories), request.ToParameters(), correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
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
            
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("GameController", nameof(GameController), nameof(CreateGameWithCategories), new { gameCode = gameRoomDto.Code }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return Ok(gameRoomDto);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("GameController", $"Exception in {nameof(CreateGameWithCategories)}", ex, request.ToParameters(), correlationId);
            }
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("{gameCode}/join")]
    public async Task<ActionResult<PlayerDto>> JoinGame(string gameCode, JoinGameRequest request)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("GameController", nameof(GameController), nameof(JoinGame), new Dictionary<string, object?> { ["gameCode"] = gameCode, ["playerName"] = request.PlayerName }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var gameRoom = await _gameService.JoinGameAsync(gameCode, request.PlayerName);
            if (gameRoom == null)
            {
                _appLogger?.LogBranchDecision("GameController", "JoinGame", "Failed", new { gameCode, playerName = request.PlayerName }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("GameController", nameof(GameController), nameof(JoinGame), new { error = "Could not join game" }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return BadRequest(new { error = "Could not join game. Game may be full or already started." });
            }

            var newPlayer = gameRoom.Players.Last();
            var playerDto = MapToPlayerDto(newPlayer);
            
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("GameController", nameof(GameController), nameof(JoinGame), new { playerId = playerDto.Id }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return Ok(playerDto);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("GameController", $"Exception in {nameof(JoinGame)}", ex, new Dictionary<string, object?> { ["gameCode"] = gameCode, ["playerName"] = request.PlayerName }, correlationId);
            }
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("{gameCode}")]
    public async Task<ActionResult<GameRoomDto>> GetGameStatus(string gameCode)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("GameController", nameof(GameController), nameof(GetGameStatus), new Dictionary<string, object?> { ["gameCode"] = gameCode }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var gameRoom = await _gameService.GetGameStatusAsync(gameCode);
            if (gameRoom == null)
            {
                _appLogger?.LogBranchDecision("GameController", "GameFound", "NotFound", new { gameCode }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("GameController", nameof(GameController), nameof(GetGameStatus), new { error = "Game not found" }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return NotFound(new { error = "Game not found" });
            }

            var gameRoomDto = await MapToGameRoomDtoAsync(gameRoom);
            
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("GameController", nameof(GameController), nameof(GetGameStatus), new { gameCode = gameRoomDto.Code, status = gameRoomDto.Status }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return Ok(gameRoomDto);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("GameController", $"Exception in {nameof(GetGameStatus)}", ex, new Dictionary<string, object?> { ["gameCode"] = gameCode }, correlationId);
            }
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("{gameCode}/categories")]
    public async Task<ActionResult> SelectCategories(string gameCode, SelectCategoriesRequest request)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("GameController", nameof(GameController), nameof(SelectCategories), new Dictionary<string, object?> { ["gameCode"] = gameCode, ["categoryIds"] = request.CategoryIds }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var success = await _gameService.SelectCategoriesAsync(gameCode, request.CategoryIds);
            if (!success)
            {
                _appLogger?.LogBranchDecision("GameController", "CategorySelection", "Failed", new { gameCode, categoryCount = request.CategoryIds.Length }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("GameController", nameof(GameController), nameof(SelectCategories), new { error = "Invalid category selection" }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return BadRequest(new { error = "Invalid category selection" });
            }

            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("GameController", nameof(GameController), nameof(SelectCategories), new { success = true }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return Ok(new { message = "Categories selected successfully" });
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("GameController", $"Exception in {nameof(SelectCategories)}", ex, new Dictionary<string, object?> { ["gameCode"] = gameCode }, correlationId);
            }
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("{gameCode}/start")]
    public async Task<ActionResult> StartGame(string gameCode, [FromBody] StartGameRequest request)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("GameController", nameof(GameController), nameof(StartGame), new Dictionary<string, object?> { ["gameCode"] = gameCode, ["creatorId"] = request.CreatorId }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            // Validate the request using the same validation as the hub
            var validation = _validationService.ValidateGameStart(gameCode, request.CreatorId);
            if (!validation.IsValid)
            {
                _appLogger?.LogBranchDecision("GameController", "GameStartValidation", "Failed", new { gameCode, errors = validation.Errors }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("GameController", nameof(GameController), nameof(StartGame), new { error = validation.ErrorMessage }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return BadRequest(new { error = $"Cannot start game: {validation.ErrorMessage}" });
            }

            var success = await _gameService.StartGameAsync(gameCode);
            if (!success)
            {
                _appLogger?.LogBranchDecision("GameController", "GameStart", "Failed", new { gameCode }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("GameController", nameof(GameController), nameof(StartGame), new { error = "Cannot start game" }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return BadRequest(new { error = "Cannot start game. Check requirements." });
            }

            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("GameController", nameof(GameController), nameof(StartGame), new { success = true }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return Ok(new { message = "Game started successfully" });
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("GameController", $"Exception in {nameof(StartGame)}", ex, new Dictionary<string, object?> { ["gameCode"] = gameCode }, correlationId);
            }
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpDelete("{gameCode}/players/{playerId}")]
    public async Task<ActionResult> LeaveGame(string gameCode, string playerId)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("GameController", nameof(GameController), nameof(LeaveGame), new Dictionary<string, object?> { ["gameCode"] = gameCode, ["playerId"] = playerId }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var success = await _gameService.LeaveGameAsync(gameCode, playerId);
            if (!success)
            {
                _appLogger?.LogBranchDecision("GameController", "LeaveGame", "Failed", new { gameCode, playerId }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("GameController", nameof(GameController), nameof(LeaveGame), new { error = "Could not leave game" }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return BadRequest(new { error = "Could not leave game" });
            }

            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("GameController", nameof(GameController), nameof(LeaveGame), new { success = true }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return Ok(new { message = "Left game successfully" });
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("GameController", $"Exception in {nameof(LeaveGame)}", ex, new Dictionary<string, object?> { ["gameCode"] = gameCode, ["playerId"] = playerId }, correlationId);
            }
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