namespace Rock_Rivals_Client.Models;

public class GameDetailsDto
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Status { get; set; }
    public int MaxPlayers { get; set; }
    public bool IsPublic { get; set; }
    public List<GamePlayerDto> Players { get; set; } = new();
    public List<int> SelectedCategories { get; set; } = new();
}

public class GamePlayerDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Score { get; set; }
    public bool IsCreator { get; set; }
    public int JoinOrder { get; set; }
    public int Status { get; set; }
}

public class GameCategoryDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}
