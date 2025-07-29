namespace Rock_Rivals_BackEnd.Models.Questions;

public class Answer
{
    public int Id { get; set; }
    public string Text { get; set; } = string.Empty;
    public bool IsCorrect { get; set; } = false;
} 