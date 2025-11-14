using System.Text.Json.Serialization;

namespace Rock_Rivals_Client.Models;

public class Question
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    [JsonPropertyName("question")]
    public string QuestionText { get; set; } = string.Empty; // Map server's "question" to "QuestionText"
    public List<Answer> Answers { get; set; } = new();
    public int CorrectAnswerIndex { get; set; }
    public bool IsUsed { get; set; } = false;
    public string CurrentPlayerId { get; set; } = string.Empty;
    public int Points { get; set; } = 100; // Default points value
    public int Duration { get; set; } = 15; // Duration in seconds for answer timer
}

public class Answer
{
    [JsonPropertyName("index")]
    public int Id { get; set; } // Map server's "index" to "Id"
    public string Text { get; set; } = string.Empty;
    public bool IsCorrect { get; set; } = false; // Added IsCorrect property
} 