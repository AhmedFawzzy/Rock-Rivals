namespace Rock_Rivals_BackEnd.Models.Questions;

public class QuestionCard
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public string Question { get; set; } = string.Empty;
    public List<Answer> Answers { get; set; } = new();
    public int CorrectAnswerIndex { get; set; }
    public bool IsUsed { get; set; } = false;
    public int Points { get; set; } = 100; // Default points for each question
} 