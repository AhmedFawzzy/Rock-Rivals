using Rock_Rivals_BackEnd.Enums;

namespace Rock_Rivals_BackEnd.Models.Game;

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
    
    // Track all player answers across all questions for sync purposes
    public Dictionary<int, Dictionary<string, int>> AllPlayerAnswers { get; set; } = new();
} 