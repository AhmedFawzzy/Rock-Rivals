using Rock_Rivals_BackEnd.Data;
using Rock_Rivals_BackEnd.Enums;
using Rock_Rivals_BackEnd.Services.Interfaces;
using Microsoft.AspNetCore.SignalR;
using Rock_Rivals_BackEnd.Hubs;

namespace Rock_Rivals_BackEnd.Services;

public class TimerService : ITimerService
{
    private readonly InMemoryStorage _storage;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly IHubContext<GameHub> _hubContext;
    private readonly ILogger<TimerService> _logger;
    private readonly Dictionary<string, Timer> _activeTimers = new();
    private readonly Dictionary<string, TimerInfo> _timerInfos = new();
    private readonly object _timerLock = new object();

    public TimerService(InMemoryStorage storage, IServiceScopeFactory serviceScopeFactory, 
                       IHubContext<GameHub> hubContext, ILogger<TimerService> logger)
    {
        _storage = storage;
        _serviceScopeFactory = serviceScopeFactory;
        _hubContext = hubContext;
        _logger = logger;
    }

    public async Task StartQuestionSelectionTimer(string gameCode, string playerId, int seconds = 60)
    {
        var timerKey = $"{gameCode}_selection_{playerId}";
        var startTime = DateTime.UtcNow;
        
        lock (_timerLock)
        {
            // Cancel existing timer if any
            if (_activeTimers.ContainsKey(timerKey))
            {
                _activeTimers[timerKey].Dispose();
                _activeTimers.Remove(timerKey);
            }

            // Start new timer
            var timer = new Timer(async _ => await HandleQuestionSelectionTimeout(gameCode, playerId), 
                                null, TimeSpan.FromSeconds(seconds), Timeout.InfiniteTimeSpan);
            _activeTimers[timerKey] = timer;
        }

        _logger.LogInformation($"Started question selection timer for player {playerId} in game {gameCode} ({seconds}s)");
        
        // Store timer info for periodic updates
        var timerInfo = new TimerInfo
        {
            GameCode = gameCode,
            PlayerId = playerId,
            Type = "QuestionSelection",
            Duration = seconds,
            StartTime = startTime,
            IsActive = true
        };
        
        var timerInfoKey = $"{gameCode}_questionselection_{playerId}_info";
        lock (_timerLock)
        {
            _timerInfos[timerInfoKey] = timerInfo;
        }
        
        // Notify all clients about the timer with exact start time
        await _hubContext.Clients.Group(gameCode).SendAsync("TimerStarted", new
        {
            Type = "QuestionSelection",
            PlayerId = playerId,
            Duration = seconds,
            StartTime = startTime,
            ServerTime = DateTime.UtcNow
        });
        
        // Start periodic timer updates
        _ = Task.Run(() => SendPeriodicTimerUpdates(gameCode, playerId, "QuestionSelection", startTime, seconds));
    }

    public async Task StartAnswerTimer(string gameCode, string playerId, int seconds = 15)
    {
        var timerKey = $"{gameCode}_answer_{playerId}";
        var startTime = DateTime.UtcNow;
        
        lock (_timerLock)
        {
            // Cancel existing timer if any
            if (_activeTimers.ContainsKey(timerKey))
            {
                _activeTimers[timerKey].Dispose();
                _activeTimers.Remove(timerKey);
            }

            // Start new timer
            var timer = new Timer(async _ => await HandleAnswerTimeout(gameCode, playerId), 
                                null, TimeSpan.FromSeconds(seconds), Timeout.InfiniteTimeSpan);
            _activeTimers[timerKey] = timer;
        }

        _logger.LogInformation($"Started answer timer for player {playerId} in game {gameCode} ({seconds}s)");
        
        // Store timer info for periodic updates
        var timerInfo = new TimerInfo
        {
            GameCode = gameCode,
            PlayerId = playerId,
            Type = "Answer",
            Duration = seconds,
            StartTime = startTime,
            IsActive = true
        };
        
        var timerInfoKey = $"{gameCode}_answer_{playerId}_info";
        lock (_timerLock)
        {
            _timerInfos[timerInfoKey] = timerInfo;
        }
        
        // Notify all clients about the timer with exact start time
        await _hubContext.Clients.Group(gameCode).SendAsync("TimerStarted", new
        {
            Type = "Answer",
            PlayerId = playerId,
            Duration = seconds,
            StartTime = startTime,
            ServerTime = DateTime.UtcNow // Include current server time for synchronization
        });
        
        // Start periodic timer updates
        _ = Task.Run(() => SendPeriodicTimerUpdates(gameCode, playerId, "Answer", startTime, seconds));
    }

    public async Task CancelTimer(string gameCode, string playerId, TimerType timerType)
    {
        var timerKey = timerType switch
        {
            TimerType.QuestionSelection => $"{gameCode}_selection_{playerId}",
            TimerType.Answer => $"{gameCode}_answer_{playerId}",
            _ => throw new ArgumentException("Invalid timer type")
        };

        var timerInfoKey = timerType switch
        {
            TimerType.QuestionSelection => $"{gameCode}_questionselection_{playerId}_info",
            TimerType.Answer => $"{gameCode}_answer_{playerId}_info",
            _ => throw new ArgumentException("Invalid timer type")
        };

        lock (_timerLock)
        {
            if (_activeTimers.ContainsKey(timerKey))
            {
                _activeTimers[timerKey].Dispose();
                _activeTimers.Remove(timerKey);
                _logger.LogInformation($"Cancelled {timerType} timer for player {playerId} in game {gameCode}");
            }
            
            // Mark timer info as inactive
            if (_timerInfos.ContainsKey(timerInfoKey))
            {
                _timerInfos[timerInfoKey].IsActive = false;
            }
        }

        // Notify clients that timer was cancelled
        await _hubContext.Clients.Group(gameCode).SendAsync("TimerCancelled", new
        {
            Type = timerType.ToString(),
            PlayerId = playerId
        });
    }

    public async Task CancelAllTimers(string gameCode)
    {
        var timersToCancel = new List<string>();
        
        lock (_timerLock)
        {
            var gameTimers = _activeTimers.Keys.Where(k => k.StartsWith($"{gameCode}_")).ToList();
            foreach (var timerKey in gameTimers)
            {
                _activeTimers[timerKey].Dispose();
                timersToCancel.Add(timerKey);
            }
            
            foreach (var timerKey in timersToCancel)
            {
                _activeTimers.Remove(timerKey);
            }
            
            // Mark all timer infos for this game as inactive
            var gameTimerInfos = _timerInfos.Keys.Where(k => k.StartsWith($"{gameCode}_")).ToList();
            foreach (var timerInfoKey in gameTimerInfos)
            {
                _timerInfos[timerInfoKey].IsActive = false;
            }
        }

        if (timersToCancel.Count > 0)
        {
            _logger.LogInformation($"Cancelled {timersToCancel.Count} timers for game {gameCode}");
            await _hubContext.Clients.Group(gameCode).SendAsync("AllTimersCancelled");
        }
    }

    private async Task HandleQuestionSelectionTimeout(string gameCode, string playerId)
    {
        try
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var gameService = scope.ServiceProvider.GetRequiredService<IGameService>();
            
            var gameRoom = await gameService.GetGameStatusAsync(gameCode);
            if (gameRoom == null || gameRoom.GameState.CurrentPlayerId != playerId)
            {
                return; // Game ended or different player's turn
            }

            _logger.LogInformation($"Question selection timeout for player {playerId} in game {gameCode}");

            // Remove the timer from tracking
            var timerKey = $"{gameCode}_selection_{playerId}";
            lock (_timerLock)
            {
                _activeTimers.Remove(timerKey);
            }

            // Advance to next player
            await gameService.AdvanceTurnAsync(gameCode);
            var updatedGameRoom = await gameService.GetGameStatusAsync(gameCode);
            var nextPlayer = await gameService.GetCurrentPlayerAsync(gameCode);

            if (nextPlayer != null)
            {
                // Notify about timeout and new turn
                await _hubContext.Clients.Group(gameCode).SendAsync("PlayerTimedOut", new
                {
                    PlayerId = playerId,
                    Type = "QuestionSelection",
                    Message = $"Player timed out during question selection"
                });

                await _hubContext.Clients.Group(gameCode).SendAsync("TurnStarted", new
                {
                    CurrentPlayerId = nextPlayer.Id,
                    TimeLimit = 60,
                    Phase = "SelectingQuestion",
                    PlayerContinues = false
                });

                // Start timer for next player
                await StartQuestionSelectionTimer(gameCode, nextPlayer.Id, 60);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error handling question selection timeout for player {playerId} in game {gameCode}");
        }
    }

    private async Task HandleAnswerTimeout(string gameCode, string playerId)
    {
        try
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var gameService = scope.ServiceProvider.GetRequiredService<IGameService>();
            var gameStateService = scope.ServiceProvider.GetRequiredService<IGameStateService>();
            
            var gameRoom = await gameService.GetGameStatusAsync(gameCode);
            if (gameRoom == null || gameRoom.GameState.CurrentQuestionId == null)
            {
                return; // Game ended or no active question
            }

            _logger.LogInformation($"Answer timeout for player {playerId} in game {gameCode}");

            // Remove the timer from tracking
            var timerKey = $"{gameCode}_answer_{playerId}";
            lock (_timerLock)
            {
                _activeTimers.Remove(timerKey);
            }

            // Process timeout as an incorrect answer (answerIndex = -1)
            // This ensures consistent behavior with incorrect answers
            await gameStateService.ProcessTimeoutAsIncorrectAnswer(gameCode, playerId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error handling answer timeout for player {playerId} in game {gameCode}");
        }
    }

    public void Dispose()
    {
        lock (_timerLock)
        {
            foreach (var timer in _activeTimers.Values)
            {
                timer.Dispose();
            }
            _activeTimers.Clear();
        }
    }

    private async Task SendPeriodicTimerUpdates(string gameCode, string playerId, string timerType, DateTime startTime, int duration)
    {
        try
        {
            var timerInfoKey = $"{gameCode}_{timerType.ToLower()}_{playerId}_info";
            
            for (int i = 0; i < duration; i++)
            {
                await Task.Delay(1000); // Wait 1 second
                
                // Check if timer is still active
                bool isActive;
                lock (_timerLock)
                {
                    isActive = _timerInfos.TryGetValue(timerInfoKey, out var timerInfo) && timerInfo.IsActive;
                }
                
                if (!isActive)
                {
                    break; // Timer was cancelled or completed
                }
                
                var elapsed = (DateTime.UtcNow - startTime).TotalSeconds;
                var remaining = Math.Max(0, duration - (int)elapsed);
                
                // Send timer update to all clients
                await _hubContext.Clients.Group(gameCode).SendAsync("TimerUpdate", new
                {
                    Type = timerType,
                    PlayerId = playerId,
                    RemainingSeconds = remaining,
                    MaxDuration = duration,
                    ServerTime = DateTime.UtcNow
                });
                
                if (remaining <= 0)
                {
                    break; // Timer expired
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error sending periodic timer updates for {timerType} timer in game {gameCode}");
        }
        finally
        {
            // Clean up timer info
            var timerInfoKey = $"{gameCode}_{timerType.ToLower()}_{playerId}_info";
            lock (_timerLock)
            {
                _timerInfos.Remove(timerInfoKey);
            }
        }
    }
}

public enum TimerType
{
    QuestionSelection,
    Answer
}

public class TimerInfo
{
    public string GameCode { get; set; } = "";
    public string PlayerId { get; set; } = "";
    public string Type { get; set; } = "";
    public int Duration { get; set; }
    public DateTime StartTime { get; set; }
    public bool IsActive { get; set; }
}
