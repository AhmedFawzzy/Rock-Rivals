using Rock_Rivals_BackEnd.Data;
using Rock_Rivals_BackEnd.Enums;
using Rock_Rivals_BackEnd.Services.Interfaces;
using Microsoft.AspNetCore.SignalR;
using Rock_Rivals_BackEnd.Hubs;
using Microsoft.Extensions.Configuration;

namespace Rock_Rivals_BackEnd.Services;

public class TimerService : ITimerService
{
    private readonly InMemoryStorage _storage;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly IHubContext<GameHub> _hubContext;
    private readonly ILogger<TimerService> _logger;
    private readonly IConfiguration _configuration;
    private readonly Dictionary<string, Timer> _activeTimers = new();
    private readonly object _timerLock = new object();

    // Timer durations from configuration
    private int QuestionSelectionDuration => _configuration.GetValue<int>("GameTimers:QuestionSelectionDuration", 60);

    public TimerService(InMemoryStorage storage, IServiceScopeFactory serviceScopeFactory, 
                       IHubContext<GameHub> hubContext, ILogger<TimerService> logger, IConfiguration configuration)
    {
        _storage = storage;
        _serviceScopeFactory = serviceScopeFactory;
        _hubContext = hubContext;
        _logger = logger;
        _configuration = configuration;
    }

    public async Task StartQuestionSelectionTimer(string gameCode, string playerId, int seconds = 60)
    {
        var timerKey = $"{gameCode}_selection_{playerId}";
        
        lock (_timerLock)
        {
            // Cancel existing timer if any
            if (_activeTimers.ContainsKey(timerKey))
            {
                _activeTimers[timerKey].Dispose();
                _activeTimers.Remove(timerKey);
            }

            // Start new timer for timeout handling only (client handles countdown)
            var timer = new Timer(async _ => await HandleQuestionSelectionTimeout(gameCode, playerId), 
                                null, TimeSpan.FromSeconds(seconds), Timeout.InfiniteTimeSpan);
            _activeTimers[timerKey] = timer;
        }

        _logger.LogInformation($"Started question selection timeout timer for player {playerId} in game {gameCode} ({seconds}s) - client handles countdown");
    }

    public async Task StartAnswerTimer(string gameCode, string playerId, int seconds = 15)
    {
        var timerKey = $"{gameCode}_answer_{playerId}";
        
        lock (_timerLock)
        {
            // Cancel existing timer if any
            if (_activeTimers.ContainsKey(timerKey))
            {
                _activeTimers[timerKey].Dispose();
                _activeTimers.Remove(timerKey);
            }

            // Start new timer for timeout handling only (client handles countdown)
            var timer = new Timer(async _ => await HandleAnswerTimeout(gameCode, playerId), 
                                null, TimeSpan.FromSeconds(seconds), Timeout.InfiniteTimeSpan);
            _activeTimers[timerKey] = timer;
        }

        _logger.LogInformation($"Started answer timeout timer for player {playerId} in game {gameCode} ({seconds}s) - client handles countdown");
    }

    public async Task CancelTimer(string gameCode, string playerId, TimerType timerType)
    {
        var timerKey = timerType switch
        {
            TimerType.QuestionSelection => $"{gameCode}_selection_{playerId}",
            TimerType.Answer => $"{gameCode}_answer_{playerId}",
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
                // Get game state mapping service to get state name
                var gameStateMapping = scope.ServiceProvider.GetRequiredService<IGameStateMappingService>();
                var selectingQuestionStateId = gameStateMapping.GetSelectingQuestionStateId();
                var currentStateName = gameStateMapping.GetStateTitleById(selectingQuestionStateId);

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
                    TimeLimit = QuestionSelectionDuration,
                    Duration = QuestionSelectionDuration, // Duration in seconds for client timer
                    Phase = currentStateName ?? "",
                    PlayerContinues = false
                });

                // Start timeout timer for next player (server only handles timeout, client handles countdown)
                await StartQuestionSelectionTimer(gameCode, nextPlayer.Id, QuestionSelectionDuration);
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

    // Periodic timer updates removed - clients handle countdown locally
}

public enum TimerType
{
    QuestionSelection,
    Answer
}
