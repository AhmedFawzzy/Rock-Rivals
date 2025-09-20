using Rock_Rivals_Client.Models;
using System.Text.Json;

namespace Rock_Rivals_Client.Services;

public class GameApiService
{
    private readonly HttpClient _httpClient;
    private readonly JsonSerializerOptions _jsonOptions;

    public GameApiService(HttpClient httpClient)
    {
        _httpClient = httpClient;
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true
        };
    }

    public async Task<GameRoom?> CreateGameWithCategoriesAsync(int[] categoryIds, string gameName = "", int maxPlayers = 4, bool isPublic = true)
    {
        try
        {
            var request = new CreateGameWithCategoriesRequest
            {
                CategoryIds = categoryIds,
                GameName = gameName,
                MaxPlayers = maxPlayers,
                IsPublic = isPublic
            };

            var json = JsonSerializer.Serialize(request, _jsonOptions);
            var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync("api/game/create-with-categories", content);
            
            if (response.IsSuccessStatusCode)
            {
                var responseContent = await response.Content.ReadAsStringAsync();
                var gameRoomDto = JsonSerializer.Deserialize<GameRoomDto>(responseContent, _jsonOptions);
                
                if (gameRoomDto != null)
                {
                    return MapToGameRoom(gameRoomDto);
                }
            }
            else
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                throw new Exception($"API Error: {response.StatusCode} - {errorContent}");
            }
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to create game: {ex.Message}", ex);
        }

        return null;
    }

    private static GameRoom MapToGameRoom(GameRoomDto dto)
    {
        return new GameRoom
        {
            Code = dto.Code,
            Name = dto.Name,
            CreatorId = dto.CreatorId,
            Players = dto.Players.Select(MapToPlayer).ToList(),
            Status = dto.Status,
            SelectedCategories = dto.SelectedCategories.Select(MapToCategory).ToList(),
            CurrentTurn = dto.CurrentTurn,
            CreatedAt = dto.CreatedAt,
            CurrentPlayerId = dto.CurrentPlayerId,
            CurrentPhase = dto.CurrentPhase.ToString(),
            MaxPlayers = dto.MaxPlayers,
            IsPublic = dto.IsPublic
        };
    }

    private static Player MapToPlayer(PlayerDto dto)
    {
        return new Player
        {
            Id = dto.Id,
            Name = dto.Name,
            Score = dto.Score,
            IsCreator = dto.IsCreator,
            JoinOrder = dto.JoinOrder,
            Status = dto.Status
        };
    }

    private static Category MapToCategory(CategoryDto dto)
    {
        return new Category
        {
            Id = dto.Id,
            Name = dto.Name,
            Description = dto.Description,
            QuestionCount = dto.QuestionCount,
            ImageFileName = dto.ImageFileName,
            ImageUrl = dto.ImageUrl
        };
    }
}

// DTOs for API communication
public class CreateGameWithCategoriesRequest
{
    public string GameName { get; set; } = string.Empty;
    public int[] CategoryIds { get; set; } = Array.Empty<int>();
    public int MaxPlayers { get; set; } = 4;
    public bool IsPublic { get; set; } = true;
}

public class GameRoomDto
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string CreatorId { get; set; } = string.Empty;
    public List<PlayerDto> Players { get; set; } = new();
    public GameStatus Status { get; set; }
    public List<CategoryDto> SelectedCategories { get; set; } = new();
    public int CurrentTurn { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CurrentPlayerId { get; set; }
    public TurnPhase CurrentPhase { get; set; }
    public int MaxPlayers { get; set; }
    public bool IsPublic { get; set; }
}

public class PlayerDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Score { get; set; }
    public bool IsCreator { get; set; }
    public int JoinOrder { get; set; }
    public PlayerStatus Status { get; set; }
}

public class CategoryDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int QuestionCount { get; set; }
    public string? ImageFileName { get; set; }
    public string? ImageUrl { get; set; }
}
