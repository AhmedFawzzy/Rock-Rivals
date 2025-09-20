using Rock_Rivals_BackEnd.Enums;

namespace Rock_Rivals_BackEnd.Models.DTOs;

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