using Rock_Rivals_BackEnd.Models.Game;

namespace Rock_Rivals_BackEnd.Services.Interfaces;

public interface IGameService
{
    Task<GameRoom> CreateGameAsync(string creatorName);
    Task<GameRoom?> JoinGameAsync(string gameCode, string playerName);
    Task<bool> SelectCategoriesAsync(string gameCode, int[] categoryIds);
    Task<bool> StartGameAsync(string gameCode);
    Task<GameRoom?> GetGameStatusAsync(string gameCode);
    Task<bool> LeaveGameAsync(string gameCode, string playerId);
    string GenerateUniqueGameCode();
    Task<Player?> GetCurrentPlayerAsync(string gameCode);
    Task<bool> AdvanceTurnAsync(string gameCode);
    Task<bool> IsPlayerTurnAsync(string gameCode, string playerId);
} 