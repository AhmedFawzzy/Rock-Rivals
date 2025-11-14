using Rock_Rivals_BackEnd.Data;
using Rock_Rivals_BackEnd.Models.Questions;
using Rock_Rivals_BackEnd.Services.Interfaces;
using System.Data;

namespace Rock_Rivals_BackEnd.Services;

public class QuestionService : IQuestionService
{
    private readonly InMemoryStorage _storage;
    private readonly IRockRivalsService _rockRivalsService;
    private readonly ILogger<QuestionService> _logger;
    private readonly IConfiguration _configuration;

    public QuestionService(InMemoryStorage storage, IRockRivalsService rockRivalsService, ILogger<QuestionService> logger, IConfiguration configuration)
    {
        _storage = storage;
        _rockRivalsService = rockRivalsService;
        _logger = logger;
        _configuration = configuration;
    }

    private string GetCategoryImageUrl(string? imageFileName)
    {
        if (string.IsNullOrEmpty(imageFileName))
            return string.Empty;
        
        var baseUrl = _configuration["Assets:BaseUrl"] ?? string.Empty;
        var categoryPath = _configuration["Assets:CategoryPath"] ?? string.Empty;
        
        // Remove leading slash from imageFileName if present
        var cleanImagePath = imageFileName.TrimStart('/');
        
        // Combine base URL, category path, and image file name
        return $"{baseUrl.TrimEnd('/')}/{categoryPath.TrimStart('/').TrimEnd('/')}/{cleanImagePath}";
    }

    public async Task<List<Category>> GetAllCategoriesAsync()
    {
        try
        {
            var categoriesData = await _rockRivalsService.GetActiveCategoriesAsync();
            var categories = new List<Category>();

            foreach (DataRow row in categoriesData.Rows)
            {
                var imageFileName = row["image"]?.ToString();
                categories.Add(new Category
                {
                    Id = Convert.ToInt32(row["id"]),
                    Name = row["title"]?.ToString() ?? "",
                    Description = row["description"]?.ToString() ?? "",
                    Image = GetCategoryImageUrl(imageFileName)
                });
            }

            return categories;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting all categories from database");
            return new List<Category>();
        }
    }

    public List<Category> GetAllCategories()
    {
        // For backward compatibility, call async method synchronously
        return GetAllCategoriesAsync().GetAwaiter().GetResult();
    }

    public async Task<Category?> GetCategoryByIdAsync(int categoryId)
    {
        try
        {
            var categoryData = await _rockRivalsService.GetCategoryByIdAsync(categoryId);
            
            if (categoryData.Rows.Count > 0)
            {
                var row = categoryData.Rows[0];
                var imageFileName = row["image"]?.ToString();
                return new Category
                {
                    Id = Convert.ToInt32(row["id"]),
                    Name = row["title"]?.ToString() ?? "",
                    Description = row["description"]?.ToString() ?? "",
                    Image = GetCategoryImageUrl(imageFileName)
                };
            }

            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting category by ID from database");
            return null;
        }
    }

    public Category? GetCategoryById(int categoryId)
    {
        // For backward compatibility, call async method synchronously
        return GetCategoryByIdAsync(categoryId).GetAwaiter().GetResult();
    }

    public async Task<List<QuestionCard>> GetQuestionsByCategoryAsync(int categoryId)
    {
        try
        {
            var questionsData = await _rockRivalsService.GetQuestionsByCategoryAsync(categoryId);
            var questions = new List<QuestionCard>();

            foreach (DataRow row in questionsData.Rows)
            {
                var questionId = Convert.ToInt32(row["id"]);
                var questionOptions = await GetQuestionOptionsByQuestionIdAsync(questionId);
                
                var answers = new List<Answer>();
                int correctAnswerIndex = 0;
                
                for (int i = 0; i < questionOptions.Rows.Count; i++)
                {
                    var optionRow = questionOptions.Rows[i];
                    var isCorrect = Convert.ToBoolean(optionRow["is_correct"]);
                    
                    answers.Add(new Answer
                    {
                        Id = Convert.ToInt32(optionRow["id"]),
                        Text = optionRow["option_text"]?.ToString() ?? "",
                        IsCorrect = isCorrect
                    });
                    
                    if (isCorrect)
                    {
                        correctAnswerIndex = i;
                    }
                }

                questions.Add(new QuestionCard
                {
                    Id = questionId,
                    CategoryId = Convert.ToInt32(row["category_id"]),
                    Question = row["title"]?.ToString() ?? "",
                    Answers = answers,
                    CorrectAnswerIndex = correctAnswerIndex,
                    Points = Convert.ToInt32(row["points"])
                });
            }

            return questions;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting questions by category from database");
            return new List<QuestionCard>();
        }
    }

    public List<QuestionCard> GetQuestionsByCategory(int categoryId)
    {
        // For backward compatibility, call async method synchronously
        return GetQuestionsByCategoryAsync(categoryId).GetAwaiter().GetResult();
    }

    public async Task<QuestionCard?> GetQuestionByIdAsync(int questionId)
    {
        try
        {
            var questionData = await _rockRivalsService.GetQuestionByIdAsync(questionId);
            
            if (questionData.Rows.Count > 0)
            {
                var row = questionData.Rows[0];
                var questionOptions = await GetQuestionOptionsByQuestionIdAsync(questionId);
                
                var answers = new List<Answer>();
                int correctAnswerIndex = 0;
                
                for (int i = 0; i < questionOptions.Rows.Count; i++)
                {
                    var optionRow = questionOptions.Rows[i];
                    var isCorrect = Convert.ToBoolean(optionRow["is_correct"]);
                    
                    answers.Add(new Answer
                    {
                        Id = Convert.ToInt32(optionRow["id"]),
                        Text = optionRow["option_text"]?.ToString() ?? "",
                        IsCorrect = isCorrect
                    });
                    
                    if (isCorrect)
                    {
                        correctAnswerIndex = i;
                    }
                }

                return new QuestionCard
                {
                    Id = questionId,
                    CategoryId = Convert.ToInt32(row["category_id"]),
                    Question = row["title"]?.ToString() ?? "",
                    Answers = answers,
                    CorrectAnswerIndex = correctAnswerIndex,
                    Points = Convert.ToInt32(row["points"])
                };
            }

            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting question by ID from database");
            return null;
        }
    }

    public QuestionCard? GetQuestionById(int questionId)
    {
        // For backward compatibility, call async method synchronously
        return GetQuestionByIdAsync(questionId).GetAwaiter().GetResult();
    }

    public async Task<QuestionCard?> GetRandomQuestionFromCategoryAsync(int categoryId, List<int> usedQuestionIds)
    {
        try
        {
            var allQuestions = await GetQuestionsByCategoryAsync(categoryId);
            var availableQuestions = allQuestions.Where(q => !usedQuestionIds.Contains(q.Id)).ToList();

            if (availableQuestions.Count == 0)
                return null;

            var random = new Random();
            return availableQuestions[random.Next(availableQuestions.Count)];
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting random question from category");
            return null;
        }
    }

    public QuestionCard? GetRandomQuestionFromCategory(int categoryId, List<int> usedQuestionIds)
    {
        // For backward compatibility, call async method synchronously
        return GetRandomQuestionFromCategoryAsync(categoryId, usedQuestionIds).GetAwaiter().GetResult();
    }

    private async Task<DataTable> GetQuestionOptionsByQuestionIdAsync(int questionId)
    {
        try
        {
            return await _rockRivalsService.GetQuestionOptionsByQuestionIdAsync(questionId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting question options by question ID");
            return new DataTable();
        }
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