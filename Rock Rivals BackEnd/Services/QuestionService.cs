using Rock_Rivals_BackEnd.Data;
using Rock_Rivals_BackEnd.Data.StaticData;
using Rock_Rivals_BackEnd.Models.Questions;
using Rock_Rivals_BackEnd.Services.Interfaces;

namespace Rock_Rivals_BackEnd.Services;

public class QuestionService : IQuestionService
{
    private readonly InMemoryStorage _storage;

    public QuestionService(InMemoryStorage storage)
    {
        _storage = storage;
    }

    public List<Category> GetAllCategories()
    {
        return CategoriesData.GetAllCategories();
    }

    public Category? GetCategoryById(int categoryId)
    {
        return CategoriesData.GetCategoryById(categoryId);
    }

    public List<QuestionCard> GetQuestionsByCategory(int categoryId)
    {
        return QuestionsData.GetQuestionsByCategory(categoryId);
    }

    public QuestionCard? GetQuestionById(int questionId)
    {
        return QuestionsData.GetQuestionById(questionId);
    }

    public QuestionCard? GetRandomQuestionFromCategory(int categoryId, List<int> usedQuestionIds)
    {
        return QuestionsData.GetRandomQuestionFromCategory(categoryId, usedQuestionIds);
    }

    public bool MarkQuestionAsUsed(int questionId, string gameCode)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        if (gameRoom == null) return false;

        if (!gameRoom.UsedQuestionIds.Contains(questionId))
        {
            gameRoom.UsedQuestionIds.Add(questionId);
            _storage.UpdateGameRoom(gameRoom);
            return true;
        }

        return false;
    }

    public bool IsQuestionUsed(int questionId, string gameCode)
    {
        var gameRoom = _storage.GetGameRoom(gameCode);
        return gameRoom?.UsedQuestionIds.Contains(questionId) ?? false;
    }
} 