namespace Rock_Rivals_BackEnd.Models.DTOs;

public class QuestionDto
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public string Question { get; set; } = string.Empty;
    public List<AnswerDto> Answers { get; set; } = new();
    public int Points { get; set; } = 100; // Points for this question
}

public class AnswerDto
{
    public int Index { get; set; }
    public string Text { get; set; } = string.Empty;
} 