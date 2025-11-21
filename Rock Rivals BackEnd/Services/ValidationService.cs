using Rock_Rivals_BackEnd.Data;
using Rock_Rivals_BackEnd.Enums;
using Rock_Rivals_BackEnd.Extensions;
using Rock_Rivals_BackEnd.Models.DTOs;
using Rock_Rivals_BackEnd.Services.Interfaces;
using System.Diagnostics;

namespace Rock_Rivals_BackEnd.Services;

public class ValidationService : IValidationService
{
    private readonly InMemoryStorage _storage;
    private readonly IQuestionService _questionService;
    private readonly IApplicationLogger? _appLogger;

    public ValidationService(InMemoryStorage storage, IQuestionService questionService, IApplicationLogger? appLogger = null)
    {
        _storage = storage;
        _questionService = questionService;
        _appLogger = appLogger;
    }

    public ValidationResult ValidateGameCreation(CreateGameRequest request)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("ValidationService", nameof(ValidationService), nameof(ValidateGameCreation), request.ToParameters(), correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var errors = new List<string>();

            // Validate creator name
            if (string.IsNullOrWhiteSpace(request.CreatorName))
            {
                errors.Add("Creator name is required");
                _appLogger?.LogBranchDecision("ValidationService", "CreatorNameValidation", "Empty", new { field = "CreatorName" }, correlationId);
            }
            else if (request.CreatorName.Length > 20)
            {
                errors.Add("Creator name must be 20 characters or less");
                _appLogger?.LogBranchDecision("ValidationService", "CreatorNameValidation", "TooLong", new { length = request.CreatorName.Length, max = 20 }, correlationId);
            }
            else if (request.CreatorName.Length < 2)
            {
                errors.Add("Creator name must be at least 2 characters");
                _appLogger?.LogBranchDecision("ValidationService", "CreatorNameValidation", "TooShort", new { length = request.CreatorName.Length, min = 2 }, correlationId);
            }

            // Validate game name
            if (!string.IsNullOrEmpty(request.GameName) && request.GameName.Length > 50)
            {
                errors.Add("Game name must be 50 characters or less");
                _appLogger?.LogBranchDecision("ValidationService", "GameNameValidation", "TooLong", new { length = request.GameName.Length, max = 50 }, correlationId);
            }

            // Validate max players
            if (request.MaxPlayers < 2 || request.MaxPlayers > 4)
            {
                errors.Add("Max players must be between 2 and 4");
                _appLogger?.LogBranchDecision("ValidationService", "MaxPlayersValidation", "InvalidRange", new { maxPlayers = request.MaxPlayers }, correlationId);
            }

            var result = new ValidationResult
            {
                IsValid = errors.Count == 0,
                Errors = errors
            };

            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("ValidationService", nameof(ValidationService), nameof(ValidateGameCreation), result, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                _appLogger.LogBranchDecision("ValidationService", "ValidationResult", result.IsValid ? "Valid" : "Invalid", new { errorCount = errors.Count }, correlationId);
            }

            return result;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("ValidationService", $"Exception in {nameof(ValidateGameCreation)}", ex, request.ToParameters(), correlationId);
            }
            throw;
        }
    }

    public ValidationResult ValidateGameCreationWithCategories(CreateGameWithCategoriesRequest request)
    {
        var baseValidation = ValidateGameCreation(new CreateGameRequest
        {
            CreatorName = "System", // Creator name is now handled by backend from JWT token
            GameName = request.GameName,
            MaxPlayers = request.MaxPlayers,
            IsPublic = request.IsPublic
        });

        var errors = baseValidation.Errors.ToList();

        // Validate categories
        if (request.CategoryIds == null || request.CategoryIds.Length == 0)
        {
            errors.Add("At least one category must be selected");
        }
        else if (request.CategoryIds.Length < 3)
        {
            errors.Add("At least 3 categories must be selected");
        }
        else if (request.CategoryIds.Length > 6)
        {
            errors.Add("No more than 6 categories can be selected");
        }
        else
        {
            // Validate that all category IDs exist
            var allCategories = _questionService.GetAllCategories();
            var validCategoryIds = allCategories.Select(c => c.Id).ToHashSet();
            var invalidCategories = request.CategoryIds.Where(id => !validCategoryIds.Contains(id)).ToList();
            
            if (invalidCategories.Any())
            {
                errors.Add($"Invalid category IDs: {string.Join(", ", invalidCategories)}");
            }

            // Check for duplicates
            if (request.CategoryIds.Length != request.CategoryIds.Distinct().Count())
            {
                errors.Add("Duplicate categories are not allowed");
            }
        }

        return new ValidationResult
        {
            IsValid = errors.Count == 0,
            Errors = errors
        };
    }

    public ValidationResult ValidatePlayerJoin(string gameCode, string playerName)
    {
        var errors = new List<string>();

        // Validate game code
        if (string.IsNullOrWhiteSpace(gameCode))
        {
            errors.Add("Game code is required");
        }

        // Validate player name
        if (string.IsNullOrWhiteSpace(playerName))
        {
            errors.Add("Player name is required");
        }
        else if (playerName.Length > 100)
        {
            errors.Add("Player name must be 100 characters or less");
        }
        else if (playerName.Length < 2)
        {
            errors.Add("Player name must be at least 2 characters");
        }

        // If basic validation passes, check game-specific rules
        if (errors.Count == 0)
        {
            var gameRoom = _storage.GetGameRoom(gameCode);
            if (gameRoom == null)
            {
                errors.Add("Game not found");
            }
            else
            {
                // Check game status - allow joining both waiting and in-progress games
                if (gameRoom.Status != GameStatus.Waiting && gameRoom.Status != GameStatus.InProgress)
                {
                    errors.Add("Game has already ended");
                }

                // Check if game is full (all players in room are active)
                if (gameRoom.Players.Count >= gameRoom.MaxPlayers)
                {
                    errors.Add("Game is full");
                }

                // Check for duplicate player names (but allow reconnection if game is in progress)
                if (gameRoom.Players.Any(p => p.Name.Equals(playerName, StringComparison.OrdinalIgnoreCase)) && 
                    gameRoom.Status == GameStatus.Waiting)
                {
                    errors.Add("A player with this name has already joined");
                }
            }
        }

        return new ValidationResult
        {
            IsValid = errors.Count == 0,
            Errors = errors
        };
    }

    public ValidationResult ValidatePlayerRejoin(string gameCode, string playerName)
    {
        // Since we now remove players entirely on disconnect, rejoin is the same as regular join
        // This method is kept for interface compatibility but delegates to regular join validation
        return ValidatePlayerJoin(gameCode, playerName);
    }

    public ValidationResult ValidateQuestionSelection(string gameCode, string playerId, int questionId)
    {
        var errors = new List<string>();

        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null)
        {
            errors.Add("Game not found");
            return new ValidationResult { IsValid = false, Errors = errors };
        }

        // Check game status
        if (gameRoom.Status != GameStatus.InProgress)
        {
            errors.Add("Game is not in progress");
        }

        // Check game phase
        if (gameRoom.GameState.CurrentPhase != TurnPhase.SelectingQuestion)
        {
            errors.Add("Not in question selection phase");
        }

        // Check if it's the player's turn
        if (gameRoom.GameState.CurrentPlayerId != playerId)
        {
            errors.Add("It's not your turn to select a question");
        }

        // Validate question exists
        var question = _questionService.GetQuestionById(questionId);
        if (question == null)
        {
            errors.Add("Question not found");
        }
        else
        {
            // Check if question is already used
            if (_questionService.IsQuestionUsed(questionId, gameCode))
            {
                errors.Add("Question has already been used");
            }

            // Check if question belongs to selected categories
            if (!gameRoom.SelectedCategories.Contains(question.CategoryId))
            {
                errors.Add("Question does not belong to a selected category");
            }
        }

        // Check player exists and is active
        var player = gameRoom.Players.FirstOrDefault(p => p.Id == playerId);
        if (player == null)
        {
            errors.Add("Player not found in game");
        }
        else if (player.Status == PlayerStatus.Disconnected)
        {
            errors.Add("Player is disconnected");
        }

        return new ValidationResult
        {
            IsValid = errors.Count == 0,
            Errors = errors
        };
    }

    public ValidationResult ValidateAnswerSubmission(string gameCode, string playerId, int answerIndex)
    {
        var errors = new List<string>();

        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null)
        {
            errors.Add("Game not found");
            return new ValidationResult { IsValid = false, Errors = errors };
        }

        // Check game status
        if (gameRoom.Status != GameStatus.InProgress)
        {
            errors.Add("Game is not in progress");
        }

        // Check game phase
        if (gameRoom.GameState.CurrentPhase != TurnPhase.AnsweringQuestion)
        {
            errors.Add("Not in question answering phase");
        }

        // Check if there's an active question
        if (gameRoom.GameState.CurrentQuestionId == null)
        {
            errors.Add("No active question");
        }

        // Check player exists and is active
        var player = gameRoom.Players.FirstOrDefault(p => p.Id == playerId);
        if (player == null)
        {
            errors.Add("Player not found in game");
        }
        else if (player.Status == PlayerStatus.Disconnected)
        {
            errors.Add("Player is disconnected");
        }

        // Check if player already answered
        if (gameRoom.GameState.PlayersAnswered.Contains(playerId))
        {
            errors.Add("Player has already answered this question");
        }

        // Validate answer index
        if (gameRoom.GameState.CurrentQuestionId.HasValue)
        {
            var question = _questionService.GetQuestionById(gameRoom.GameState.CurrentQuestionId.Value);
            if (question != null)
            {
                if (answerIndex < 0 || answerIndex >= question.Answers.Count)
                {
                    errors.Add("Invalid answer index");
                }
            }
        }

        // Check if it's the player's turn to answer
        var canAnswer = DetermineIfPlayerCanAnswer(gameRoom, playerId);
        if (!canAnswer)
        {
            errors.Add("It's not your turn to answer");
        }

        return new ValidationResult
        {
            IsValid = errors.Count == 0,
            Errors = errors
        };
    }

    public ValidationResult ValidateGameStart(string gameCode, string creatorId)
    {
        var errors = new List<string>();

        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null)
        {
            errors.Add("Game not found");
            return new ValidationResult { IsValid = false, Errors = errors };
        }

        // Check if player is in the game
        var player = gameRoom.Players.FirstOrDefault(p => p.Id == creatorId);
        if (player == null)
        {
            errors.Add("Player is not in this game");
        }

        // Allow any player to start the game if all players have joined (for auto-start timer)
        // Otherwise, only the creator can start
        if (gameRoom.Players.Count == gameRoom.MaxPlayers)
        {
            // All players have joined - any player can start (auto-start timer scenario)
            // No additional check needed
        }
        else if (gameRoom.CreatorId != creatorId)
        {
            // Not all players have joined - only creator can start
            errors.Add("Only the game creator can start the game before all players join");
        }

        // Check game status
        if (gameRoom.Status != GameStatus.Waiting)
        {
            errors.Add("Game has already started or ended");
        }

        // Check minimum players
        if (gameRoom.Players.Count < 2)
        {
            errors.Add("At least 2 players are required to start the game");
        }

        // Check if the number of players equals the defined maximum players
        if (gameRoom.Players.Count != gameRoom.MaxPlayers)
        {
            errors.Add($"Game requires exactly {gameRoom.MaxPlayers} players to start. Current players: {gameRoom.Players.Count}");
        }

        // Check categories are selected
        if (gameRoom.SelectedCategories.Count < 3)
        {
            errors.Add("At least 3 categories must be selected before starting");
        }

        return new ValidationResult
        {
            IsValid = errors.Count == 0,
            Errors = errors
        };
    }

    private bool DetermineIfPlayerCanAnswer(Models.Game.GameRoom gameRoom, string playerId)
    {
        if (gameRoom.GameState.PlayersAnswered.Count == 0)
        {
            // First answer: only the question selector can answer
            return gameRoom.GameState.CurrentPlayerId == playerId;
        }

        // Subsequent answers: check turn order
        var activePlayers = gameRoom.Players
            .Where(p => p.Status != PlayerStatus.Disconnected)
            .OrderBy(p => p.JoinOrder)
            .ToList();

        var lastAnsweredPlayer = gameRoom.GameState.PlayersAnswered.Last();
        var lastAnsweredIndex = activePlayers.FindIndex(p => p.Id == lastAnsweredPlayer);
        
        if (lastAnsweredIndex == -1) return false;

        var nextPlayerIndex = (lastAnsweredIndex + 1) % activePlayers.Count;
        var nextPlayer = activePlayers[nextPlayerIndex];

        return nextPlayer.Id == playerId;
    }
}


