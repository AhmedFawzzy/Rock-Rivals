using Rock_Rivals_BackEnd.Models.Questions;

namespace Rock_Rivals_BackEnd.Services.Interfaces;

public interface IQuestionService
{
    List<Category> GetAllCategories();
    Category? GetCategoryById(int categoryId);
    QuestionCard? GetRandomQuestionFromCategory(int categoryId, List<int> usedQuestionIds);
    QuestionCard? GetQuestionById(int questionId);
    bool MarkQuestionAsUsed(int questionId, string gameCode);
    List<QuestionCard> GetQuestionsByCategory(int categoryId);
    bool IsQuestionUsed(int questionId, string gameCode);
} 