namespace Rock_Rivals_Client.Models;

public class Player
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Score { get; set; }
    public bool IsCreator { get; set; }
    public int JoinOrder { get; set; }
    public string Status { get; set; } = string.Empty;
} 