namespace Rock_Rivals_Client.Models;

public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int QuestionCount { get; set; }
    public string? ImageFileName { get; set; }
    public string? ImageUrl { get; set; }
} 