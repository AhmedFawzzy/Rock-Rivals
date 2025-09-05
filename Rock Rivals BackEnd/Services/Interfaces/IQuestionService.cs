using Rock_Rivals_BackEnd.Models.Questions;

namespace Rock_Rivals_BackEnd.Services.Interfaces;

public interface IQuestionService
{
    // Synchronous methods (for backward compatibility)
    List<Category> GetAllCategories();
    Category? GetCategoryById(int categoryId);
    QuestionCard? GetRandomQuestionFromCategory(int categoryId, List<int> usedQuestionIds);
    QuestionCard? GetQuestionById(int questionId);
    List<QuestionCard> GetQuestionsByCategory(int categoryId);
    bool MarkQuestionAsUsed(int questionId, string gameCode);
    bool IsQuestionUsed(int questionId, string gameCode);
    
    // Asynchronous methods (preferred for database operations)
    Task<List<Category>> GetAllCategoriesAsync();
    Task<Category?> GetCategoryByIdAsync(int categoryId);
    Task<QuestionCard?> GetRandomQuestionFromCategoryAsync(int categoryId, List<int> usedQuestionIds);
    Task<QuestionCard?> GetQuestionByIdAsync(int questionId);
    Task<List<QuestionCard>> GetQuestionsByCategoryAsync(int categoryId);
} 