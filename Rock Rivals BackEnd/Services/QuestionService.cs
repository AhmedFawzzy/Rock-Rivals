using Rock_Rivals_BackEnd.Data;
using Rock_Rivals_BackEnd.Models.Questions;
using Rock_Rivals_BackEnd.Services.Interfaces;
using System.Data;
using System.Diagnostics;

namespace Rock_Rivals_BackEnd.Services;

public class QuestionService : IQuestionService
{
    private readonly InMemoryStorage _storage;
    private readonly IRockRivalsService _rockRivalsService;
    private readonly ILogger<QuestionService> _logger;
    private readonly IConfiguration _configuration;
    private readonly IApplicationLogger? _appLogger;

    public QuestionService(InMemoryStorage storage, IRockRivalsService rockRivalsService, ILogger<QuestionService> logger, IConfiguration configuration, IApplicationLogger? appLogger = null)
    {
        _storage = storage;
        _rockRivalsService = rockRivalsService;
        _logger = logger;
        _configuration = configuration;
        _appLogger = appLogger;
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
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("QuestionService", nameof(QuestionService), nameof(GetAllCategoriesAsync), null, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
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

            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("QuestionService", nameof(QuestionService), nameof(GetAllCategoriesAsync), new { count = categories.Count }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return categories;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error getting all categories from database");
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("QuestionService", $"Exception in {nameof(GetAllCategoriesAsync)}", ex, null, correlationId);
            }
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
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("QuestionService", nameof(QuestionService), nameof(GetCategoryByIdAsync), new Dictionary<string, object?> { ["categoryId"] = categoryId }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var categoryData = await _rockRivalsService.GetCategoryByIdAsync(categoryId);
            
            if (categoryData.Rows.Count > 0)
            {
                var row = categoryData.Rows[0];
                var imageFileName = row["image"]?.ToString();
                var result = new Category
                {
                    Id = Convert.ToInt32(row["id"]),
                    Name = row["title"]?.ToString() ?? "",
                    Description = row["description"]?.ToString() ?? "",
                    Image = GetCategoryImageUrl(imageFileName)
                };

                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("QuestionService", nameof(QuestionService), nameof(GetCategoryByIdAsync), new { categoryId = result.Id, name = result.Name }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }

                return result;
            }

            _appLogger?.LogBranchDecision("QuestionService", "CategoryFound", "NotFound", new { categoryId }, correlationId);
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("QuestionService", nameof(QuestionService), nameof(GetCategoryByIdAsync), null, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return null;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error getting category by ID from database");
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("QuestionService", $"Exception in {nameof(GetCategoryByIdAsync)}", ex, new Dictionary<string, object?> { ["categoryId"] = categoryId }, correlationId);
            }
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
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("QuestionService", nameof(QuestionService), nameof(GetQuestionsByCategoryAsync), new Dictionary<string, object?> { ["categoryId"] = categoryId }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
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

            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("QuestionService", nameof(QuestionService), nameof(GetQuestionsByCategoryAsync), new { count = questions.Count }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return questions;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error getting questions by category from database");
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("QuestionService", $"Exception in {nameof(GetQuestionsByCategoryAsync)}", ex, new Dictionary<string, object?> { ["categoryId"] = categoryId }, correlationId);
            }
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
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("QuestionService", nameof(QuestionService), nameof(GetQuestionByIdAsync), new Dictionary<string, object?> { ["questionId"] = questionId }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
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

                var result = new QuestionCard
                {
                    Id = questionId,
                    CategoryId = Convert.ToInt32(row["category_id"]),
                    Question = row["title"]?.ToString() ?? "",
                    Answers = answers,
                    CorrectAnswerIndex = correctAnswerIndex,
                    Points = Convert.ToInt32(row["points"])
                };

                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("QuestionService", nameof(QuestionService), nameof(GetQuestionByIdAsync), new { questionId = result.Id, categoryId = result.CategoryId }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }

                return result;
            }

            _appLogger?.LogBranchDecision("QuestionService", "QuestionFound", "NotFound", new { questionId }, correlationId);
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("QuestionService", nameof(QuestionService), nameof(GetQuestionByIdAsync), null, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return null;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error getting question by ID from database");
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("QuestionService", $"Exception in {nameof(GetQuestionByIdAsync)}", ex, new Dictionary<string, object?> { ["questionId"] = questionId }, correlationId);
            }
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
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("QuestionService", nameof(QuestionService), nameof(GetRandomQuestionFromCategoryAsync), new Dictionary<string, object?> { ["categoryId"] = categoryId, ["usedCount"] = usedQuestionIds.Count }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var allQuestions = await GetQuestionsByCategoryAsync(categoryId);
            var availableQuestions = allQuestions.Where(q => !usedQuestionIds.Contains(q.Id)).ToList();

            if (availableQuestions.Count == 0)
            {
                _appLogger?.LogBranchDecision("QuestionService", "AvailableQuestions", "None", new { categoryId, totalQuestions = allQuestions.Count, usedCount = usedQuestionIds.Count }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("QuestionService", nameof(QuestionService), nameof(GetRandomQuestionFromCategoryAsync), null, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return null;
            }

            var random = new Random();
            var result = availableQuestions[random.Next(availableQuestions.Count)];
            
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("QuestionService", nameof(QuestionService), nameof(GetRandomQuestionFromCategoryAsync), new { questionId = result.Id, availableCount = availableQuestions.Count }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return result;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error getting random question from category");
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("QuestionService", $"Exception in {nameof(GetRandomQuestionFromCategoryAsync)}", ex, new Dictionary<string, object?> { ["categoryId"] = categoryId }, correlationId);
            }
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
        var correlationId = _appLogger?.GetCurrentCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.LogMethodEntry("QuestionService", nameof(QuestionService), nameof(GetQuestionOptionsByQuestionIdAsync), new Dictionary<string, object?> { ["questionId"] = questionId }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var result = await _rockRivalsService.GetQuestionOptionsByQuestionIdAsync(questionId);
            stopwatch.Stop();
            
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("QuestionService", nameof(QuestionService), nameof(GetQuestionOptionsByQuestionIdAsync), new { rowCount = result.Rows.Count }, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return result;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Error getting question options by question ID");
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("QuestionService", $"Exception in {nameof(GetQuestionOptionsByQuestionIdAsync)}", ex, new Dictionary<string, object?> { ["questionId"] = questionId }, correlationId);
            }
            return new DataTable();
        }
    }

    public bool MarkQuestionAsUsed(int questionId, string gameCode)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("QuestionService", nameof(QuestionService), nameof(MarkQuestionAsUsed), new Dictionary<string, object?> { ["questionId"] = questionId, ["gameCode"] = gameCode }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var gameRoom = _storage.GetGameRoom(gameCode);
            if (gameRoom == null)
            {
                _appLogger?.LogBranchDecision("QuestionService", "GameRoomExists", "NotFound", new { gameCode }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("QuestionService", nameof(QuestionService), nameof(MarkQuestionAsUsed), false, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return false;
            }

            if (!gameRoom.UsedQuestionIds.Contains(questionId))
            {
                gameRoom.UsedQuestionIds.Add(questionId);
                _storage.UpdateGameRoom(gameRoom);
                _appLogger?.LogStateChange("QuestionService", "QuestionMarkedAsUsed", null, new { questionId, gameCode }, correlationId);
                stopwatch.Stop();
                if (_appLogger != null && correlationId != null)
                {
                    _appLogger.LogMethodExit("QuestionService", nameof(QuestionService), nameof(MarkQuestionAsUsed), true, stopwatch.Elapsed.TotalMilliseconds, correlationId);
                }
                return true;
            }

            _appLogger?.LogBranchDecision("QuestionService", "QuestionAlreadyUsed", "AlreadyUsed", new { questionId, gameCode }, correlationId);
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("QuestionService", nameof(QuestionService), nameof(MarkQuestionAsUsed), false, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return false;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("QuestionService", $"Exception in {nameof(MarkQuestionAsUsed)}", ex, new Dictionary<string, object?> { ["questionId"] = questionId, ["gameCode"] = gameCode }, correlationId);
            }
            throw;
        }
    }

    public bool IsQuestionUsed(int questionId, string gameCode)
    {
        var correlationId = _appLogger?.GetCurrentCorrelationId() ?? _appLogger?.GenerateCorrelationId();
        if (_appLogger != null && correlationId != null)
        {
            _appLogger.SetCorrelationId(correlationId);
            _appLogger.LogMethodEntry("QuestionService", nameof(QuestionService), nameof(IsQuestionUsed), new Dictionary<string, object?> { ["questionId"] = questionId, ["gameCode"] = gameCode }, correlationId);
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var gameRoom = _storage.GetGameRoom(gameCode);
            var result = gameRoom?.UsedQuestionIds.Contains(questionId) ?? false;
            stopwatch.Stop();
            
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogMethodExit("QuestionService", nameof(QuestionService), nameof(IsQuestionUsed), result, stopwatch.Elapsed.TotalMilliseconds, correlationId);
            }

            return result;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            if (_appLogger != null && correlationId != null)
            {
                _appLogger.LogError("QuestionService", $"Exception in {nameof(IsQuestionUsed)}", ex, new Dictionary<string, object?> { ["questionId"] = questionId, ["gameCode"] = gameCode }, correlationId);
            }
            throw;
        }
    }
} 