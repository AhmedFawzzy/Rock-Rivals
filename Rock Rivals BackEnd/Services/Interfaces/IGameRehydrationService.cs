using Rock_Rivals_BackEnd.Models.Game;

namespace Rock_Rivals_BackEnd.Services.Interfaces;

/// <summary>
/// Service for re-hydrating game sessions from database when they don't exist in memory
/// </summary>
public interface IGameRehydrationService
{
    /// <summary>
    /// Re-hydrate a game session from database by game code
    /// </summary>
    /// <param name="gameCode">The game code to re-hydrate</param>
    /// <returns>The reconstructed GameRoom or null if not found in database</returns>
    Task<GameRoom?> RehydrateGameAsync(string gameCode);
    
    /// <summary>
    /// Re-hydrate a game session from database by game ID
    /// </summary>
    /// <param name="gameId">The database game ID to re-hydrate</param>
    /// <returns>The reconstructed GameRoom or null if not found in database</returns>
    Task<GameRoom?> RehydrateGameAsync(int gameId);
    
    /// <summary>
    /// Check if a game exists in memory
    /// </summary>
    /// <param name="gameCode">The game code to check</param>
    /// <returns>True if game exists in memory, false otherwise</returns>
    Task<bool> IsGameInMemoryAsync(string gameCode);
    
    /// <summary>
    /// Ensure a game exists in memory, re-hydrating from database if necessary
    /// </summary>
    /// <param name="gameCode">The game code to ensure exists</param>
    /// <returns>The GameRoom from memory or re-hydrated from database, or null if not found</returns>
    Task<GameRoom?> EnsureGameInMemoryAsync(string gameCode);
}
