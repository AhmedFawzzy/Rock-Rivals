using Rock_Rivals_BackEnd.Services.Interfaces;
using System.Collections.Concurrent;
using System.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Rock_Rivals_BackEnd.Services;

public class TimerMappingService : ITimerMappingService
{
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly ILogger<TimerMappingService> _logger;
    private readonly ConcurrentDictionary<int, int> _durationsByStateId = new();
    private bool _initialized = false;
    private readonly object _initLock = new();

    // Default fallback values (from appsettings.json)
    private const int DefaultQuestionSelectionDuration = 60;
    private const int DefaultAnswerPhaseDuration = 15;
    private const int DefaultReadingTimeDuration = 5;
    private const int DefaultUIFeedbackDelay = 2;
    private const int DefaultQuestionEndDelay = 4;
    private const int DefaultAutoStartTimerDuration = 30;

    public TimerMappingService(IServiceScopeFactory serviceScopeFactory, ILogger<TimerMappingService> logger)
    {
        _serviceScopeFactory = serviceScopeFactory;
        _logger = logger;
    }

    public async Task InitializeAsync()
    {
        if (_initialized) return;

        lock (_initLock)
        {
            if (_initialized) return;
        }

        try
        {
            // Create a scope to access scoped services
            using var scope = _serviceScopeFactory.CreateScope();
            var rockRivalsService = scope.ServiceProvider.GetRequiredService<IRockRivalsService>();
            var dataTable = await rockRivalsService.GetActiveTimerSummariesAsync();
            
            lock (_initLock)
            {
                if (_initialized) return; // Double-check after async call
                
                foreach (DataRow row in dataTable.Rows)
                {
                    var stateId = Convert.ToInt32(row["state_id"]);
                    var duration = Convert.ToInt32(row["duration"]);
                    
                    _durationsByStateId[stateId] = duration;
                }

                _initialized = true;
                _logger.LogInformation($"Initialized timer mapping with {_durationsByStateId.Count} timer configurations");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error initializing timer mapping");
            throw;
        }
    }

    public int? GetDurationByStateId(int stateId)
    {
        if (!_initialized)
        {
            InitializeAsync().Wait();
        }

        return _durationsByStateId.TryGetValue(stateId, out var duration) ? duration : null;
    }

    public int GetQuestionSelectionDuration()
    {
        // Timer table: state_id 9 = "Question Selection Timer" (60 seconds)
        // Game state: ID 8 = "Waiting for Question Selection"
        // Use timer table state_id 9
        var duration = GetDurationByStateId(9);
        return duration ?? DefaultQuestionSelectionDuration;
    }

    public int GetAnswerPhaseDuration()
    {
        // Timer table: state_id 11 = "Answer Timer" (15 seconds)
        // Game state: ID 10 = "Waiting for Answer"
        // Use timer table state_id 11
        var duration = GetDurationByStateId(11);
        return duration ?? DefaultAnswerPhaseDuration;
    }

    public int GetReadingTimeDuration()
    {
        // Reading time is typically 5 seconds, not tied to a specific state
        // We can use a default or look for a specific timer type
        return DefaultReadingTimeDuration;
    }

    public int GetUIFeedbackDelay()
    {
        // UI feedback delay is typically 2 seconds, not tied to a specific state
        return DefaultUIFeedbackDelay;
    }

    public int GetQuestionEndDelay()
    {
        // State ID 13: "Showing Message"
        // Timer table shows state_id 13 for Message Display Timer
        var duration = GetDurationByStateId(13);
        return duration ?? DefaultQuestionEndDelay;
    }

    public int GetAutoStartTimerDuration()
    {
        // Timer table: state_id 1 = "Auto-Start Timer" (30 seconds)
        // This timer starts automatically when all players have joined
        var duration = GetDurationByStateId(7);
        return duration ?? DefaultAutoStartTimerDuration;
    }
}

