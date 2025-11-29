using System.Data;

namespace Rock_Rivals_BackEnd.Services.Interfaces;

public interface IRockRivalsService
{
    // Hub Operations (Main Game Operations)
    Task<int> CreateGameAsync(string creatorId, string gameName, string creatorName, int maxPlayers = 4, string code = "");
    Task<int> CreatePlayerAsync(int gameId, string playerName, string playerId, bool isCreator, int joinOrder);
    Task<bool> AddCategoryToGameAsync(int gameId, int categoryId);
    Task<bool> UpdateGameStatusAsync(int gameId, int newState);
    Task<bool> UpdatePlayerStatusAsync(int gameId, int playerId, int newStatus);
    Task<bool> UpdatePlayerConnectionIdAsync(int gameId, string playerId, string connectionId);
    
    // Data Retrieval
    Task<DataTable> GetGameByCodeAsync(string gameCode);
    Task<DataTable> GetGameByIdAsync(int gameId);
    Task<DataTable> GetPlayersByGameIdAsync(int gameId);
    Task<DataTable> GetCategoriesByGameIdAsync(int gameId);
    Task<DataTable> GetPlayerByIdAsync(int playerId);
    
    // Active Game Operations
    Task<bool> UpdateActiveGameAsync(int id, string code, string title, int type, int currentState, int creatorPlayerId, string ipAddress, int isActive, int isCompleted, DateTime? startedAt, DateTime? completedAt);
    Task<bool> DeleteActiveGameAsync(int id);
    Task<bool> EndGameAsync(int id);
    Task<DataTable> GetAllActiveGamesAsync();
    Task<DataTable> GetActiveGamesByUserIdAsync(string userId);
    Task<DataTable> CheckPlayerActiveGameAsync(string playerId);
    Task<DataTable> GetActiveGameByIdAsync(int gameId);
    Task<DataTable> GetActiveGameByCodeAsync(string gameCode);
    
    // Active Game Categories Operations
    Task<bool> UpdateActiveGameCategoryAsync(int id, int gameId, int categoryId);
    Task<bool> DeleteActiveGameCategoryAsync(int id);
    Task<DataTable> GetAllActiveGameCategoriesAsync();
    Task<DataTable> GetActiveGameCategoryByIdAsync(int id);
    Task<DataTable> GetActiveGameCategoriesByGameIdAsync(int gameId);
    
    // Active Game Players Operations
    Task<bool> UpdateActiveGamePlayerAsync(int id, int gameId, int playerId, string playerName, int joinOrder, int playerStatus, int points, int questionsAnswered, int correctAnswers, int isCurrentTurn, DateTime? joinedDate, DateTime? leftDate);
    Task<bool> DeleteActiveGamePlayerAsync(int id);
    Task<DataTable> GetAllActiveGamePlayersAsync();
    Task<DataTable> GetActiveGamePlayerByIdAsync(int id);
    Task<DataTable> GetActiveGamePlayersByGameIdAsync(int gameId);
    Task<bool> UpdateActiveGamePlayerStatusAsync(int playerRecordId, int newStatus);
    Task<bool> LeaveGamePlayerAsync(string gameCode, string playerId, int playerStatus);
    
    // Active Game Questions Operations
    Task<bool> InsertActiveGameQuestionAsync(int gameId, int questionId, int categoryId);
    Task<bool> UpdateActiveGameQuestionAsync(int id, int gameId, int questionId, int isSelected, DateTime? selectedDate, int categoryId);
    Task<bool> DeleteActiveGameQuestionAsync(int id);
    Task<DataTable> GetAllActiveGameQuestionsAsync();
    Task<DataTable> GetActiveGameQuestionByIdAsync(int id);
    Task<DataTable> GetActiveGameQuestionsByGameIdAsync(int gameId);
    
    // Categories Operations
    Task<bool> InsertCategoryAsync(string title, string description, int isActive, int parentId, int isEnabled, string entryUser);
    Task<bool> UpdateCategoryAsync(int id, string title, string description, int isActive, int parentId, int isEnabled, string updateUser);
    Task<bool> DeleteCategoryAsync(int id);
    Task<DataTable> GetAllCategoriesAsync();
    Task<DataTable> GetCategoryByIdAsync(int id);
    Task<DataTable> GetActiveCategoriesAsync();
    Task<DataTable> GetCategoriesByParentAsync(int parentId);
    Task<DataTable> GetEnabledCategoriesAsync();
    
    // Game Player Answers Operations
    Task<bool> InsertGamePlayerAnswerAsync(int gameId, int turnPlayerId, int nextPlayerId, int questionId, int selectedOptionId, int isCorrect, int points, int timeTakenSeconds);
    Task<bool> UpdateGamePlayerAnswerAsync(int id, int gameId, int turnPlayerId, int nextPlayerId, int questionId, int selectedOptionId, int isCorrect, int points, int timeTakenSeconds);
    Task<bool> DeleteGamePlayerAnswerAsync(int id);
    Task<DataTable> GetAllGamePlayerAnswersAsync();
    Task<DataTable> GetGamePlayerAnswerByIdAsync(int id);
    Task<DataTable> GetGamePlayerAnswersByGameIdAsync(int gameId);
    Task<DataTable> GetGamePlayerAnswersByPlayerIdAsync(int playerId);
    
    // Game Rounds Operations
    Task<bool> InsertGameRoundAsync(int gameId, int points, int isAnswered, int isCorrect, int turnPlayerId, int nextPlayerId);
    Task<bool> UpdateGameRoundAsync(int id, int gameId, int points, int isAnswered, int isCorrect, int turnPlayerId, int nextPlayerId);
    Task<bool> DeleteGameRoundAsync(int id);
    Task<DataTable> GetAllGameRoundsAsync();
    Task<DataTable> GetGameRoundByIdAsync(int id);
    Task<DataTable> GetGameRoundsByGameIdAsync(int gameId);
    
    // Question Options Operations
    Task<bool> InsertQuestionOptionAsync(int questionId, string optionText, int isCorrect, int optionOrder);
    Task<bool> UpdateQuestionOptionAsync(int id, int questionId, string optionText, int isCorrect, int optionOrder);
    Task<bool> DeleteQuestionOptionAsync(int id);
    Task<DataTable> GetAllQuestionOptionsAsync();
    Task<DataTable> GetQuestionOptionByIdAsync(int id);
    Task<DataTable> GetQuestionOptionsByQuestionIdAsync(int questionId);
    Task<DataTable> GetCorrectQuestionOptionsAsync(int questionId);
    Task<DataTable> GetQuestionOptionsByOrderAsync(int optionOrder);
    
    // Questions Operations
    Task<bool> InsertQuestionAsync(int categoryId, string title, int points, int difficultyLevel, int isActive, string entryUser);
    Task<bool> UpdateQuestionAsync(int id, int categoryId, string title, int points, int difficultyLevel, int isActive, string updateUser);
    Task<bool> DeleteQuestionAsync(int id);
    Task<DataTable> GetAllQuestionsAsync();
    Task<DataTable> GetQuestionByIdAsync(int id);
    Task<DataTable> GetQuestionsByCategoryAsync(int categoryId);
    Task<DataTable> GetActiveQuestionsAsync();
    Task<DataTable> GetQuestionsByDifficultyAsync(int difficultyLevel);
    
    // Game States Operations
    Task<DataTable> GetAllGameStatesAsync();
    Task<DataTable> GetGameStateByIdAsync(int id);
    Task<DataTable> GetActiveGameStatesAsync();
    
    // Timer Summary Operations
    Task<DataTable> GetActiveTimerSummariesAsync();
    Task<DataTable> GetTimerSummaryByStateIdAsync(int stateId);
}
