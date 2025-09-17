namespace Rock_Rivals_BackEnd.Models.Questions;

public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? ImageFileName { get; set; }
    public List<QuestionCard> QuestionCards { get; set; } = new();
} 