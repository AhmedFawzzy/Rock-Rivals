using Rock_Rivals_BackEnd.Enums;

namespace Rock_Rivals_BackEnd.Models.DTOs;

public class PlayerDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Score { get; set; }
    public bool IsCreator { get; set; }
    public int JoinOrder { get; set; }
    public PlayerStatus Status { get; set; }
} 