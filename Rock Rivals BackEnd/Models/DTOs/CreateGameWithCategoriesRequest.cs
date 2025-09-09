namespace Rock_Rivals_BackEnd.Models.DTOs;

public class CreateGameWithCategoriesRequest
{
    public string CreatorName { get; set; } = string.Empty;
    public string GameName { get; set; } = string.Empty;
    public int[] CategoryIds { get; set; } = Array.Empty<int>();
    public int MaxPlayers { get; set; } = 4;
    public bool IsPublic { get; set; } = true;
} 