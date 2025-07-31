namespace Rock_Rivals_BackEnd.Models.DTOs;

public class CreateGameRequest
{
    public string CreatorName { get; set; } = string.Empty;
    public string GameName { get; set; } = string.Empty;
}

public class JoinGameRequest
{
    public string PlayerName { get; set; } = string.Empty;
}

public class SelectCategoriesRequest
{
    public int[] CategoryIds { get; set; } = Array.Empty<int>();
} 