namespace Rock_Rivals_Client.Models;

public class Question
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public string QuestionText { get; set; } = string.Empty; // Renamed back to QuestionText to avoid naming conflict
    public List<Answer> Answers { get; set; } = new();
    public int CorrectAnswerIndex { get; set; }
    public bool IsUsed { get; set; } = false;
    public string CurrentPlayerId { get; set; } = string.Empty;
}

public class Answer
{
    public int Id { get; set; } // Changed from Index to Id
    public string Text { get; set; } = string.Empty;
    public bool IsCorrect { get; set; } = false; // Added IsCorrect property
} 