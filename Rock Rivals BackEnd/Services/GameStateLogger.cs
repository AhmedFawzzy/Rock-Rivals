using Rock_Rivals_BackEnd.Data;
using Rock_Rivals_BackEnd.Models.Game;
using Rock_Rivals_BackEnd.Models.Logging;
using Rock_Rivals_BackEnd.Models.Questions;
using Rock_Rivals_BackEnd.Services.Interfaces;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Rock_Rivals_BackEnd.Services;

public class GameStateLogger : IGameStateLogger
{
    private readonly InMemoryStorage _storage;
    private readonly ILogger<GameStateLogger> _logger;
    private readonly IConfiguration _configuration;
    private readonly string _logsDirectory;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly SemaphoreSlim _fileLock = new(1, 1);

    public GameStateLogger(InMemoryStorage storage, ILogger<GameStateLogger> logger, IConfiguration configuration)
    {
        _storage = storage;
        _logger = logger;
        _configuration = configuration;
        
        // Configure logs directory
        _logsDirectory = _configuration["GameLogs:Directory"] ?? Path.Combine(Directory.GetCurrentDirectory(), "logs", "game-states");
        Directory.CreateDirectory(_logsDirectory);

        // Configure JSON serialization
        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new JsonStringEnumConverter() },
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };
    }

    public async Task LogGameEventAsync(string gameCode, string eventType, object? eventData = null, Dictionary<string, object>? metadata = null)
    {
        try
        {
            var gameRoom = _storage.GetGameRoom(gameCode);
            if (gameRoom == null) return;

            var logEvent = CreateBaseLogEvent(gameRoom, eventType);
            logEvent.EventData = eventData;
            logEvent.Metadata = metadata;

            await WriteLogEventAsync(logEvent);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging game event {EventType} for game {GameCode}", eventType, gameCode);
        }
    }

    public async Task LogGameCreatedAsync(GameRoom gameRoom, string creatorId)
    {
        try
        {
            var logEvent = CreateBaseLogEvent(gameRoom, "GameCreated");
            logEvent.EventData = new
            {
                CreatorId = creatorId,
                GameName = gameRoom.Name,
                MaxPlayers = gameRoom.MaxPlayers,
                IsPublic = gameRoom.IsPublic,
                CreatedAt = gameRoom.CreatedAt
            };

            await WriteLogEventAsync(logEvent);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging game creation for game {GameCode}", gameRoom.Code);
        }
    }

    public async Task LogPlayerJoinedAsync(GameRoom gameRoom, Player player)
    {
        try
        {
            var logEvent = CreateBaseLogEvent(gameRoom, "PlayerJoined");
            logEvent.EventData = new
            {
                PlayerId = player.Id,
                PlayerName = player.Name,
                IsCreator = player.IsCreator,
                JoinOrder = player.JoinOrder,
                JoinedAt = DateTime.UtcNow
            };

            await WriteLogEventAsync(logEvent);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging player join for game {GameCode}, player {PlayerId}", gameRoom.Code, player.Id);
        }
    }

    public async Task LogPlayerLeftAsync(string gameCode, Player player, string reason = "")
    {
        try
        {
            var gameRoom = _storage.GetGameRoom(gameCode);
            if (gameRoom == null) return;

            var logEvent = CreateBaseLogEvent(gameRoom, "PlayerLeft");
            logEvent.EventData = new
            {
                PlayerId = player.Id,
                PlayerName = player.Name,
                Reason = reason,
                FinalScore = player.Score,
                LeftAt = DateTime.UtcNow
            };

            await WriteLogEventAsync(logEvent);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging player leave for game {GameCode}, player {PlayerId}", gameCode, player.Id);
        }
    }

    public async Task LogPlayerDisconnectedAsync(string gameCode, Player player, string reason = "")
    {
        try
        {
            var gameRoom = _storage.GetGameRoom(gameCode);
            if (gameRoom == null) return;

            var logEvent = CreateBaseLogEvent(gameRoom, "PlayerDisconnected");
            logEvent.EventData = new
            {
                PlayerId = player.Id,
                PlayerName = player.Name,
                Reason = reason,
                DisconnectedAt = DateTime.UtcNow,
                CurrentScore = player.Score
            };

            await WriteLogEventAsync(logEvent);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging player disconnection for game {GameCode}, player {PlayerId}", gameCode, player.Id);
        }
    }

    public async Task LogPlayerReconnectedAsync(GameRoom gameRoom, Player player)
    {
        try
        {
            var logEvent = CreateBaseLogEvent(gameRoom, "PlayerReconnected");
            logEvent.EventData = new
            {
                PlayerId = player.Id,
                PlayerName = player.Name,
                ReconnectedAt = DateTime.UtcNow,
                CurrentScore = player.Score
            };

            await WriteLogEventAsync(logEvent);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging player reconnection for game {GameCode}, player {PlayerId}", gameRoom.Code, player.Id);
        }
    }

    public async Task LogGameStartedAsync(GameRoom gameRoom)
    {
        try
        {
            var logEvent = CreateBaseLogEvent(gameRoom, "GameStarted");
            logEvent.EventData = new
            {
                StartedAt = DateTime.UtcNow,
                PlayerCount = gameRoom.Players.Count,
                SelectedCategories = gameRoom.SelectedCategories,
                FirstPlayerId = gameRoom.GameState.CurrentPlayerId
            };

            await WriteLogEventAsync(logEvent);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging game start for game {GameCode}", gameRoom.Code);
        }
    }

    public async Task LogCategoriesSelectedAsync(string gameCode, List<Category> categories)
    {
        try
        {
            var gameRoom = _storage.GetGameRoom(gameCode);
            if (gameRoom == null) return;

            var logEvent = CreateBaseLogEvent(gameRoom, "CategoriesSelected");
            logEvent.EventData = new
            {
                SelectedAt = DateTime.UtcNow,
                Categories = categories.Select(c => new
                {
                    CategoryId = c.Id,
                    CategoryName = c.Name,
                    QuestionCount = c.QuestionCards.Count,
                    ImageFileName = c.Image
                }).ToList()
            };

            await WriteLogEventAsync(logEvent);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging category selection for game {GameCode}", gameCode);
        }
    }

    public async Task LogTurnStartedAsync(GameRoom gameRoom, Player currentPlayer, bool playerContinues = false)
    {
        try
        {
            var logEvent = CreateBaseLogEvent(gameRoom, "TurnStarted");
            logEvent.EventData = new
            {
                CurrentPlayerId = currentPlayer.Id,
                CurrentPlayerName = currentPlayer.Name,
                PlayerContinues = playerContinues,
                TurnStartedAt = DateTime.UtcNow,
                Phase = gameRoom.GameState.CurrentPhase.ToString(),
                TimeLimit = 60 // Default time limit for question selection
            };

            await WriteLogEventAsync(logEvent);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging turn start for game {GameCode}", gameRoom.Code);
        }
    }

    public async Task LogQuestionSelectedAsync(GameRoom gameRoom, QuestionCard question, Player selector)
    {
        try
        {
            var logEvent = CreateBaseLogEvent(gameRoom, "QuestionSelected");
            logEvent.CurrentQuestion = new QuestionLogInfo
            {
                QuestionId = question.Id,
                CategoryId = question.CategoryId,
                QuestionText = question.Question,
                Points = question.Points,
                CorrectAnswerIndex = question.CorrectAnswerIndex,
                Answers = question.Answers.Select(a => a.Text).ToList(),
                SelectedAt = DateTime.UtcNow,
                TimeLimit = 15 // Time limit for answering
            };

            logEvent.EventData = new
            {
                SelectorId = selector.Id,
                SelectorName = selector.Name,
                SelectedAt = DateTime.UtcNow
            };

            await WriteLogEventAsync(logEvent);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging question selection for game {GameCode}", gameRoom.Code);
        }
    }

    public async Task LogAnswerSubmittedAsync(GameRoom gameRoom, QuestionCard question, Player player, int answerIndex, bool isCorrect, int pointsAwarded)
    {
        try
        {
            var logEvent = CreateBaseLogEvent(gameRoom, "AnswerSubmitted");
            logEvent.EventData = new
            {
                QuestionId = question.Id,
                PlayerId = player.Id,
                PlayerName = player.Name,
                AnswerIndex = answerIndex,
                AnswerText = answerIndex >= 0 && answerIndex < question.Answers.Count ? question.Answers[answerIndex].Text : "No answer",
                IsCorrect = isCorrect,
                PointsAwarded = pointsAwarded,
                SubmittedAt = DateTime.UtcNow,
                NewScore = player.Score
            };

            await WriteLogEventAsync(logEvent);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging answer submission for game {GameCode}", gameRoom.Code);
        }
    }

    public async Task LogQuestionCompletedAsync(GameRoom gameRoom, QuestionCard question, Dictionary<string, int> playerAnswers, List<Player> correctPlayers)
    {
        try
        {
            var logEvent = CreateBaseLogEvent(gameRoom, "QuestionCompleted");
            
            var playerAnswerDetails = new Dictionary<string, PlayerAnswerInfo>();
            foreach (var answer in playerAnswers)
            {
                var player = gameRoom.Players.FirstOrDefault(p => p.Id == answer.Key);
                if (player != null)
                {
                    var isCorrect = answer.Value == question.CorrectAnswerIndex;
                    playerAnswerDetails[answer.Key] = new PlayerAnswerInfo
                    {
                        PlayerId = player.Id,
                        PlayerName = player.Name,
                        AnswerIndex = answer.Value,
                        AnswerText = answer.Value >= 0 && answer.Value < question.Answers.Count ? question.Answers[answer.Value].Text : "No answer",
                        IsCorrect = isCorrect,
                        AnsweredAt = DateTime.UtcNow,
                        PointsAwarded = isCorrect ? question.Points : 0
                    };
                }
            }

            logEvent.CurrentQuestion = new QuestionLogInfo
            {
                QuestionId = question.Id,
                CategoryId = question.CategoryId,
                QuestionText = question.Question,
                Points = question.Points,
                CorrectAnswerIndex = question.CorrectAnswerIndex,
                Answers = question.Answers.Select(a => a.Text).ToList(),
                SelectedAt = DateTime.UtcNow,
                PlayerAnswers = playerAnswerDetails
            };

            logEvent.EventData = new
            {
                CompletedAt = DateTime.UtcNow,
                CorrectPlayers = correctPlayers.Select(p => new { p.Id, p.Name, p.Score }).ToList(),
                TotalAnswers = playerAnswers.Count,
                CorrectAnswers = correctPlayers.Count
            };

            await WriteLogEventAsync(logEvent);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging question completion for game {GameCode}", gameRoom.Code);
        }
    }

    public async Task LogGameCompletedAsync(GameRoom gameRoom, string reason, Player? winner = null)
    {
        try
        {
            var logEvent = CreateBaseLogEvent(gameRoom, "GameCompleted");
            
            var finalScores = gameRoom.Players.OrderByDescending(p => p.Score).ToList();
            
            logEvent.EventData = new
            {
                CompletedAt = DateTime.UtcNow,
                Reason = reason,
                Duration = DateTime.UtcNow - gameRoom.CreatedAt,
                Winner = winner != null ? new { winner.Id, winner.Name, winner.Score } : null,
                FinalScores = finalScores.Select((p, index) => new
                {
                    Rank = index + 1,
                    PlayerId = p.Id,
                    PlayerName = p.Name,
                    Score = p.Score,
                    QuestionsAnswered = 0, // TODO: Track this in player stats
                    CorrectAnswers = 0 // TODO: Track this in player stats
                }).ToList(),
                TotalQuestions = gameRoom.UsedQuestionIds.Count,
                TotalPlayers = gameRoom.Players.Count
            };

            await WriteLogEventAsync(logEvent);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging game completion for game {GameCode}", gameRoom.Code);
        }
    }

    public async Task LogGameCancelledAsync(GameRoom gameRoom, Player cancelledBy)
    {
        try
        {
            var logEvent = CreateBaseLogEvent(gameRoom, "GameCancelled");
            logEvent.EventData = new
            {
                CancelledBy = new { Id = cancelledBy.Id, Name = cancelledBy.Name, IsCreator = cancelledBy.IsCreator },
                CancelledAt = DateTime.UtcNow,
                GameDuration = DateTime.UtcNow - gameRoom.CreatedAt,
                PlayersInGame = gameRoom.Players.Count,
                GameStatus = gameRoom.Status.ToString(),
                SelectedCategories = gameRoom.SelectedCategories.Count,
                Reason = "Game cancelled by creator"
            };

            await WriteLogEventAsync(logEvent);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging game cancellation for game {GameCode}", gameRoom.Code);
        }
    }

    public async Task LogTurnTimeoutAsync(string gameCode, Player player, string phase)
    {
        try
        {
            var gameRoom = _storage.GetGameRoom(gameCode);
            if (gameRoom == null) return;

            var logEvent = CreateBaseLogEvent(gameRoom, "TurnTimeout");
            logEvent.EventData = new
            {
                PlayerId = player.Id,
                PlayerName = player.Name,
                Phase = phase,
                TimedOutAt = DateTime.UtcNow
            };

            await WriteLogEventAsync(logEvent);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging turn timeout for game {GameCode}", gameCode);
        }
    }

    public async Task LogTurnReorganizedAsync(string gameCode, Player previousPlayer, Player newPlayer, string reason)
    {
        try
        {
            var gameRoom = _storage.GetGameRoom(gameCode);
            if (gameRoom == null) return;

            var logEvent = CreateBaseLogEvent(gameRoom, "TurnReorganized");
            logEvent.EventData = new
            {
                PreviousPlayerId = previousPlayer.Id,
                PreviousPlayerName = previousPlayer.Name,
                NewPlayerId = newPlayer.Id,
                NewPlayerName = newPlayer.Name,
                Reason = reason,
                ReorganizedAt = DateTime.UtcNow
            };

            await WriteLogEventAsync(logEvent);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging turn reorganization for game {GameCode}", gameCode);
        }
    }

    public async Task LogGameStateSnapshotAsync(GameRoom gameRoom, string reason = "")
    {
        try
        {
            var logEvent = CreateBaseLogEvent(gameRoom, "GameStateSnapshot");
            logEvent.EventData = new
            {
                Reason = reason,
                SnapshotAt = DateTime.UtcNow,
                GameDuration = DateTime.UtcNow - gameRoom.CreatedAt,
                UsedQuestions = gameRoom.UsedQuestionIds.Count,
                CurrentQuestionId = gameRoom.GameState.CurrentQuestionId,
                PlayersAnswered = gameRoom.GameState.PlayersAnswered.Count
            };

            await WriteLogEventAsync(logEvent);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging game state snapshot for game {GameCode}", gameRoom.Code);
        }
    }

    public async Task<List<GameLogEvent>> GetGameLogsAsync(string gameCode, DateTime? fromTime = null, DateTime? toTime = null)
    {
        try
        {
            var logFile = GetLogFilePath(gameCode);
            if (!File.Exists(logFile))
                return new List<GameLogEvent>();

            var logs = new List<GameLogEvent>();
            var lines = await File.ReadAllLinesAsync(logFile);

            foreach (var line in lines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;

                try
                {
                    var logEvent = JsonSerializer.Deserialize<GameLogEvent>(line, _jsonOptions);
                    if (logEvent != null)
                    {
                        // Filter by time range if specified
                        if (fromTime.HasValue && logEvent.Timestamp < fromTime.Value) continue;
                        if (toTime.HasValue && logEvent.Timestamp > toTime.Value) continue;

                        logs.Add(logEvent);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to deserialize log line: {Line}", line);
                }
            }

            return logs.OrderBy(l => l.Timestamp).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error reading game logs for {GameCode}", gameCode);
            return new List<GameLogEvent>();
        }
    }

    public async Task<List<GameLogEvent>> GetRecentLogsAsync(int count = 100, string? eventType = null)
    {
        try
        {
            var allLogs = new List<GameLogEvent>();
            var logFiles = Directory.GetFiles(_logsDirectory, "*.json").OrderByDescending(f => File.GetLastWriteTime(f));

            foreach (var logFile in logFiles.Take(10)) // Check last 10 log files
            {
                var lines = await File.ReadAllLinesAsync(logFile);
                foreach (var line in lines.Reverse().Take(count))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;

                    try
                    {
                        var logEvent = JsonSerializer.Deserialize<GameLogEvent>(line, _jsonOptions);
                        if (logEvent != null)
                        {
                            if (eventType == null || logEvent.EventType == eventType)
                            {
                                allLogs.Add(logEvent);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to deserialize log line: {Line}", line);
                    }
                }

                if (allLogs.Count >= count) break;
            }

            return allLogs.OrderByDescending(l => l.Timestamp).Take(count).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error reading recent logs");
            return new List<GameLogEvent>();
        }
    }

    public async Task<string> ExportLogsAsync(string gameCode, string format = "json")
    {
        try
        {
            var logs = await GetGameLogsAsync(gameCode);
            var timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
            var exportFileName = $"game_{gameCode}_export_{timestamp}.{format}";
            var exportPath = Path.Combine(_logsDirectory, "exports", exportFileName);

            Directory.CreateDirectory(Path.GetDirectoryName(exportPath)!);

            if (format.ToLower() == "json")
            {
                var json = JsonSerializer.Serialize(logs, _jsonOptions);
                await File.WriteAllTextAsync(exportPath, json);
            }
            else
            {
                throw new NotSupportedException($"Export format '{format}' is not supported");
            }

            return exportPath;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exporting logs for game {GameCode}", gameCode);
            throw;
        }
    }

    private GameLogEvent CreateBaseLogEvent(GameRoom gameRoom, string eventType)
    {
        return new GameLogEvent
        {
            GameCode = gameRoom.Code,
            EventType = eventType,
            GameStatus = gameRoom.Status,
            CurrentPhase = gameRoom.GameState.CurrentPhase,
            CurrentPlayerId = gameRoom.GameState.CurrentPlayerId,
            PlayerCount = gameRoom.Players.Count,
            ActivePlayers = gameRoom.Players.Count(p => p.Status == Enums.PlayerStatus.Active),
            GameCreatedAt = gameRoom.CreatedAt,
            GameDuration = DateTime.UtcNow - gameRoom.CreatedAt,
            PlayerDetails = gameRoom.Players.Select(p => new PlayerLogInfo
            {
                PlayerId = p.Id,
                PlayerName = p.Name,
                Score = p.Score,
                Status = p.Status,
                IsCreator = p.IsCreator,
                JoinOrder = p.JoinOrder,
                JoinedAt = null, // TODO: Add JoinedAt to Player model
                LastActivity = p.LastActivity,
                ConnectionId = p.ConnectionId,
                QuestionsAnswered = 0, // TODO: Track this in player stats
                CorrectAnswers = 0 // TODO: Track this in player stats
            }).ToList(),
            SelectedCategories = gameRoom.SelectedCategories?.Select(categoryId => 
            {
                // This would need to be enhanced to get actual category details
                return new CategoryLogInfo
                {
                    CategoryId = categoryId,
                    CategoryName = $"Category {categoryId}", // Would need to fetch from service
                    QuestionCount = 0, // Would need to fetch from service
                    UsedQuestions = gameRoom.UsedQuestionIds.Count(qid => qid == categoryId) // Simplified
                };
            }).ToList()
        };
    }

    private async Task WriteLogEventAsync(GameLogEvent logEvent)
    {
        await _fileLock.WaitAsync();
        try
        {
            var logFile = GetLogFilePath(logEvent.GameCode);
            var logLine = JsonSerializer.Serialize(logEvent, _jsonOptions);

            await File.AppendAllTextAsync(logFile, logLine + Environment.NewLine);
        }
        finally
        {
            _fileLock.Release();
        }
    }

    private string GetLogFilePath(string gameCode)
    {
        var date = DateTime.UtcNow.ToString("yyyy-MM-dd");
        var fileName = $"game_{gameCode}_{date}.json";
        return Path.Combine(_logsDirectory, fileName);
    }
}
