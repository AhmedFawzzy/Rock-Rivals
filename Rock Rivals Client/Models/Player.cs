namespace Rock_Rivals_Client.Models;

public enum PlayerStatus
{
    Waiting,
    Active,
    Answered,
    Disconnected,
    LeaveGame
}

public class Player
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Score { get; set; }
    public bool IsCreator { get; set; }
    public int JoinOrder { get; set; }
    public PlayerStatus Status { get; set; } = PlayerStatus.Waiting;
} 