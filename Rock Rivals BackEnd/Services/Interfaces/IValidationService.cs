using Rock_Rivals_BackEnd.Models.DTOs;

namespace Rock_Rivals_BackEnd.Services.Interfaces;

public interface IValidationService
{
    ValidationResult ValidateGameCreation(CreateGameRequest request);
    ValidationResult ValidateGameCreationWithCategories(CreateGameWithCategoriesRequest request);
    ValidationResult ValidatePlayerJoin(string gameCode, string playerName);
    ValidationResult ValidateQuestionSelection(string gameCode, string playerId, int questionId);
    ValidationResult ValidateAnswerSubmission(string gameCode, string playerId, int answerIndex);
    ValidationResult ValidateGameStart(string gameCode, string creatorId);
}
