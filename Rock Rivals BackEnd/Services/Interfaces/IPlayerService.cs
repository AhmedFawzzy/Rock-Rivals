using Rock_Rivals_BackEnd.Models.Game;

namespace Rock_Rivals_BackEnd.Services.Interfaces;

public interface IPlayerService
{
    Task<Player> CreatePlayerAsync(string name, string gameCode, bool isCreator, string? userId = null);
    Task<Player?> GetPlayerAsync(string playerId);
    Task<List<Player>> GetGamePlayersAsync(string gameCode);
    Task<bool> UpdatePlayerScoreAsync(string playerId, int points);
    Task<bool> SetPlayerConnectionAsync(string playerId, string connectionId);
    Task<bool> UpdatePlayerStatusAsync(string playerId, Rock_Rivals_BackEnd.Enums.PlayerStatus status);
} 