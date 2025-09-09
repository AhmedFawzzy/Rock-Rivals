using Rock_Rivals_BackEnd.Enums;

namespace Rock_Rivals_BackEnd.Models.Game;

public class GameRoom
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string CreatorId { get; set; } = string.Empty;
    public List<Player> Players { get; set; } = new();
    public GameStatus Status { get; set; } = GameStatus.Waiting;
    public List<int> SelectedCategories { get; set; } = new();
    public int CurrentTurn { get; set; } = 0;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public GameState GameState { get; set; } = new();
    public List<int> UsedQuestionIds { get; set; } = new();
    public GameMode Mode { get; set; } = GameMode.TurnMode;
    public int MaxPlayers { get; set; } = 4;
    public bool IsPublic { get; set; } = true;
    public DateTime? GracePeriodEndTime { get; set; } = null; // For creator disconnection grace period
    public bool IsStaticRoom { get; set; } = false; // Static rooms persist even when all players disconnect
    public DateTime LastActivity { get; set; } = DateTime.UtcNow; // Track last activity for cleanup
} 