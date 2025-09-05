namespace Rock_Rivals_Client.Models;

public enum TurnPhase
{
    SelectingQuestion,
    AnsweringQuestion,
    QuestionEnded
}

public class GameState
{
    public string CurrentPlayerId { get; set; } = string.Empty;
    public DateTime TurnStartTime { get; set; } = DateTime.UtcNow;
    public bool QuestionInProgress { get; set; } = false;
    public List<string> PlayersAnswered { get; set; } = new();
    public TurnPhase CurrentPhase { get; set; } = TurnPhase.SelectingQuestion;
    public int? CurrentQuestionId { get; set; }
    public Dictionary<string, int> PlayerAnswers { get; set; } = new();
    public DateTime QuestionStartTime { get; set; }
    public bool IsQuestionRepeated { get; set; } = false;
    public int QuestionRepeatCount { get; set; } = 0;
}
