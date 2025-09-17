using Rock_Rivals_BackEnd.Enums;
using System.Text.Json.Serialization;

namespace Rock_Rivals_BackEnd.Models.Logging;

public class GameLogEvent
{
    [JsonPropertyName("eventId")]
    public string EventId { get; set; } = Guid.NewGuid().ToString();

    [JsonPropertyName("timestamp")]
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    [JsonPropertyName("gameCode")]
    public string GameCode { get; set; } = string.Empty;

    [JsonPropertyName("eventType")]
    public string EventType { get; set; } = string.Empty;

    [JsonPropertyName("gameStatus")]
    public GameStatus GameStatus { get; set; }

    [JsonPropertyName("currentPhase")]
    public TurnPhase? CurrentPhase { get; set; }

    [JsonPropertyName("currentPlayerId")]
    public string? CurrentPlayerId { get; set; }

    [JsonPropertyName("playerCount")]
    public int PlayerCount { get; set; }

    [JsonPropertyName("activePlayers")]
    public int ActivePlayers { get; set; }

    [JsonPropertyName("gameCreatedAt")]
    public DateTime? GameCreatedAt { get; set; }

    [JsonPropertyName("gameDuration")]
    public TimeSpan? GameDuration { get; set; }

    [JsonPropertyName("eventData")]
    public object? EventData { get; set; }

    [JsonPropertyName("playerDetails")]
    public List<PlayerLogInfo>? PlayerDetails { get; set; }

    [JsonPropertyName("selectedCategories")]
    public List<CategoryLogInfo>? SelectedCategories { get; set; }

    [JsonPropertyName("currentQuestion")]
    public QuestionLogInfo? CurrentQuestion { get; set; }

    [JsonPropertyName("metadata")]
    public Dictionary<string, object>? Metadata { get; set; }
}

public class PlayerLogInfo
{
    [JsonPropertyName("playerId")]
    public string PlayerId { get; set; } = string.Empty;

    [JsonPropertyName("playerName")]
    public string PlayerName { get; set; } = string.Empty;

    [JsonPropertyName("score")]
    public int Score { get; set; }

    [JsonPropertyName("status")]
    public PlayerStatus Status { get; set; }

    [JsonPropertyName("isCreator")]
    public bool IsCreator { get; set; }

    [JsonPropertyName("joinOrder")]
    public int JoinOrder { get; set; }

    [JsonPropertyName("joinedAt")]
    public DateTime? JoinedAt { get; set; }

    [JsonPropertyName("lastActivity")]
    public DateTime? LastActivity { get; set; }

    [JsonPropertyName("connectionId")]
    public string? ConnectionId { get; set; }

    [JsonPropertyName("questionsAnswered")]
    public int QuestionsAnswered { get; set; }

    [JsonPropertyName("correctAnswers")]
    public int CorrectAnswers { get; set; }
}

public class CategoryLogInfo
{
    [JsonPropertyName("categoryId")]
    public int CategoryId { get; set; }

    [JsonPropertyName("categoryName")]
    public string CategoryName { get; set; } = string.Empty;

    [JsonPropertyName("questionCount")]
    public int QuestionCount { get; set; }

    [JsonPropertyName("usedQuestions")]
    public int UsedQuestions { get; set; }

    [JsonPropertyName("imageUrl")]
    public string? ImageUrl { get; set; }
}

public class QuestionLogInfo
{
    [JsonPropertyName("questionId")]
    public int QuestionId { get; set; }

    [JsonPropertyName("categoryId")]
    public int CategoryId { get; set; }

    [JsonPropertyName("questionText")]
    public string QuestionText { get; set; } = string.Empty;

    [JsonPropertyName("points")]
    public int Points { get; set; }

    [JsonPropertyName("correctAnswerIndex")]
    public int CorrectAnswerIndex { get; set; }

    [JsonPropertyName("answers")]
    public List<string> Answers { get; set; } = new();

    [JsonPropertyName("selectedAt")]
    public DateTime SelectedAt { get; set; }

    [JsonPropertyName("timeLimit")]
    public int TimeLimit { get; set; }

    [JsonPropertyName("playerAnswers")]
    public Dictionary<string, PlayerAnswerInfo>? PlayerAnswers { get; set; }
}

public class PlayerAnswerInfo
{
    [JsonPropertyName("playerId")]
    public string PlayerId { get; set; } = string.Empty;

    [JsonPropertyName("playerName")]
    public string PlayerName { get; set; } = string.Empty;

    [JsonPropertyName("answerIndex")]
    public int AnswerIndex { get; set; }

    [JsonPropertyName("answerText")]
    public string AnswerText { get; set; } = string.Empty;

    [JsonPropertyName("isCorrect")]
    public bool IsCorrect { get; set; }

    [JsonPropertyName("answeredAt")]
    public DateTime AnsweredAt { get; set; }

    [JsonPropertyName("responseTime")]
    public TimeSpan ResponseTime { get; set; }

    [JsonPropertyName("pointsAwarded")]
    public int PointsAwarded { get; set; }
}
