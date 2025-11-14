using Rock_Rivals_BackEnd.Enums;

namespace Rock_Rivals_BackEnd.Services.Interfaces;

public interface IGameStateService
{
    Task<bool> TransitionToPhase(string gameCode, TurnPhase newPhase);
    Task<bool> StartFirstTurn(string gameCode);
    Task<bool> StartNewTurn(string gameCode);
    Task<bool> ContinuePlayerTurn(string gameCode, string playerId);
    Task<bool> StartAnsweringPhase(string gameCode, int questionId);
    Task<bool> ProcessAnswer(string gameCode, string playerId, int answerIndex);
    Task<bool> ProcessTimeoutAsIncorrectAnswer(string gameCode, string playerId);
    Task<bool> HandleQuestionSelectionTimeout(string gameCode, string playerId);
    Task<bool> EndQuestion(string gameCode, bool playerContinues = false, string continuingPlayerId = "");
    Task HandlePlayerDisconnection(string gameCode, string playerId);
    Task<bool> CheckAndHandleGameEnd(string gameCode);
}
