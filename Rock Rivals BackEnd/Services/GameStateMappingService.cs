using Rock_Rivals_BackEnd.Models.Entities;
using Rock_Rivals_BackEnd.Services.Interfaces;
using System.Collections.Concurrent;
using System.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Rock_Rivals_BackEnd.Services;

public class GameStateMappingService : IGameStateMappingService
{
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly ILogger<GameStateMappingService> _logger;
    private readonly ConcurrentDictionary<int, GameStateModel> _gameStatesById = new();
    private readonly ConcurrentDictionary<string, int> _gameStateIdsByTitle = new();
    private bool _initialized = false;
    private readonly object _initLock = new();

    public GameStateMappingService(IServiceScopeFactory serviceScopeFactory, ILogger<GameStateMappingService> logger)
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
            var dataTable = await rockRivalsService.GetActiveGameStatesAsync();
            
            lock (_initLock)
            {
                if (_initialized) return; // Double-check after async call
                
                foreach (DataRow row in dataTable.Rows)
                {
                    var gameState = new GameStateModel
                    {
                        Id = Convert.ToInt32(row["id"]),
                        Title = row["title"]?.ToString() ?? "",
                        Description = row["description"]?.ToString() ?? "",
                        IsActive = Convert.ToBoolean(row["is_active"])
                    };

                    _gameStatesById[gameState.Id] = gameState;
                    _gameStateIdsByTitle[gameState.Title.ToLowerInvariant()] = gameState.Id;
                }

                _initialized = true;
                _logger.LogInformation($"Initialized game state mapping with {_gameStatesById.Count} states");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error initializing game state mapping");
            throw;
        }
    }

    public int? GetStateIdByTitle(string title)
    {
        if (!_initialized)
        {
            InitializeAsync().Wait();
        }

        return _gameStateIdsByTitle.TryGetValue(title.ToLowerInvariant(), out var id) ? id : null;
    }

    public string? GetStateTitleById(int id)
    {
        if (!_initialized)
        {
            InitializeAsync().Wait();
        }

        return _gameStatesById.TryGetValue(id, out var state) ? state.Title : null;
    }

    public string? GetStateDescriptionById(int id)
    {
        if (!_initialized)
        {
            InitializeAsync().Wait();
        }

        return _gameStatesById.TryGetValue(id, out var state) ? state.Description : null;
    }

    // Helper methods for common states based on the database data provided
    public int GetSelectingQuestionStateId()
    {
        // ID 8: "Waiting for Question Selection"
        return GetStateIdByTitle("Waiting for Question Selection") ?? 8;
    }

    public int GetAnsweringQuestionStateId()
    {
        // ID 10: "Waiting for Answer"
        return GetStateIdByTitle("Waiting for Answer") ?? 10;
    }

    public int GetQuestionSelectedStateId()
    {
        // ID 9: "Question Selected"
        return GetStateIdByTitle("Question Selected") ?? 9;
    }

    public int GetAnswerSubmittedStateId()
    {
        // ID 11: "Answer Submitted"
        return GetStateIdByTitle("Answer Submitted") ?? 11;
    }

    public int GetEvaluatingAnswerStateId()
    {
        // ID 12: "Evaluating Answer"
        return GetStateIdByTitle("Evaluating Answer") ?? 12;
    }

    public int GetShowingMessageStateId()
    {
        // ID 13: "Showing Message"
        return GetStateIdByTitle("Showing Message") ?? 13;
    }
}

