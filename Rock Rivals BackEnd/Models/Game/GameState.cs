namespace Rock_Rivals_BackEnd.Models.Game;

public class GameState
{
    public string? TurnOwnerId { get; set; } // NEW: Who selected the question (fixed rotation)
    public int TurnStreak { get; set; } = 0;
    public string CurrentPlayerId { get; set; } = string.Empty;
    public DateTime TurnStartTime { get; set; } = DateTime.UtcNow;
    public bool QuestionInProgress { get; set; } = false;
    public List<string> PlayersAnswered { get; set; } = new();
    
    // Use database game state ID instead of enum
    // ID 8: "Waiting for Question Selection" (SelectingQuestion)
    // ID 10: "Waiting for Answer" (AnsweringQuestion)
    // ID 13: "Showing Message" (ShowingResults)
    public int? CurrentGameStateId { get; set; }
    
    // Keep TurnPhase for backward compatibility during transition (deprecated)
    [Obsolete("Use CurrentGameStateId instead. This property is kept for backward compatibility.")]
    public Enums.TurnPhase? CurrentPhase { get; set; }
    
    public int? CurrentQuestionId { get; set; }
    public Dictionary<string, int> PlayerAnswers { get; set; } = new();
    public DateTime QuestionStartTime { get; set; }
    public bool IsQuestionRepeated { get; set; } = false;
    public int QuestionRepeatCount { get; set; } = 0;
    
    // Track all player answers across all questions for sync purposes
    public Dictionary<int, Dictionary<string, int>> AllPlayerAnswers { get; set; } = new();
}