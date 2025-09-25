namespace Rock_Rivals_Client.Models;

public enum GameStatus
{
    Waiting,
    InProgress,
    Ended
}

public enum GameMode
{
    TurnMode,
    SpeedMode
}

public class GameRoom
{
    public string Id { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string CreatorId { get; set; } = string.Empty;
    public List<Player> Players { get; set; } = new();
    public GameStatus Status { get; set; } = GameStatus.Waiting;
    public List<Category> SelectedCategories { get; set; } = new();
    public int CurrentTurn { get; set; } = 0;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? CurrentPlayerId { get; set; }
    public TurnPhase CurrentPhase { get; set; } = TurnPhase.SelectingQuestion;
    public GameMode Mode { get; set; } = GameMode.TurnMode;
    public int MaxPlayers { get; set; } = 4;
    public bool IsPublic { get; set; } = true;
} 