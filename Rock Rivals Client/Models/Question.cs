namespace Rock_Rivals_Client.Models;

public class Question
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public string QuestionText { get; set; } = string.Empty;
    public List<Answer> Answers { get; set; } = new();
    public string CurrentPlayerId { get; set; } = string.Empty;
}

public class Answer
{
    public int Index { get; set; }
    public string Text { get; set; } = string.Empty;
} 