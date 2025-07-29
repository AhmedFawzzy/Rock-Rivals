namespace Rock_Rivals_Client.Models;

public class GameRoom
{
    public string Code { get; set; } = string.Empty;
    public string CreatorId { get; set; } = string.Empty;
    public List<Player> Players { get; set; } = new();
    public string Status { get; set; } = string.Empty;
    public List<int> SelectedCategories { get; set; } = new();
    public int CurrentTurn { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CurrentPlayerId { get; set; }
    public string CurrentPhase { get; set; } = string.Empty;
} 