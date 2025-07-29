using Rock_Rivals_BackEnd.Enums;

namespace Rock_Rivals_BackEnd.Models.Game;

public class Player
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string GameRoomId { get; set; } = string.Empty;
    public int Score { get; set; } = 0;
    public bool IsCreator { get; set; } = false;
    public int JoinOrder { get; set; } = 0;
    public string ConnectionId { get; set; } = string.Empty;
    public PlayerStatus Status { get; set; } = PlayerStatus.Waiting;
    public DateTime LastActivity { get; set; } = DateTime.UtcNow;
} 