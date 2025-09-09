using Rock_Rivals_BackEnd.Models.Entities;
using Rock_Rivals_BackEnd.Services.Interfaces;

namespace Rock_Rivals_BackEnd.Services;

public interface IDataSeedingService
{
    Task<bool> SeedCategoriesAsync();
    Task<bool> SeedQuestionsAsync();
    Task<bool> SeedAllDataAsync();
    Task<bool> IsDataSeededAsync();
}

public class DataSeedingService : IDataSeedingService
{
    private readonly IRockRivalsService _rockRivalsService;
    private readonly ILogger<DataSeedingService> _logger;

    public DataSeedingService(IRockRivalsService rockRivalsService, ILogger<DataSeedingService> logger)
    {
        _rockRivalsService = rockRivalsService;
        _logger = logger;
    }

    public async Task<bool> SeedAllDataAsync()
    {
        try
        {
            _logger.LogInformation("Starting data seeding process...");

            // Check if data is already seeded
            if (await IsDataSeededAsync())
            {
                _logger.LogInformation("Data already seeded, skipping...");
                return true;
            }

            // Seed categories first
            var categoriesSeeded = await SeedCategoriesAsync();
            if (!categoriesSeeded)
            {
                _logger.LogError("Failed to seed categories");
                return false;
            }

            // Seed questions and options
            var questionsSeeded = await SeedQuestionsAsync();
            if (!questionsSeeded)
            {
                _logger.LogError("Failed to seed questions");
                return false;
            }

            _logger.LogInformation("Data seeding completed successfully");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during data seeding");
            return false;
        }
    }

    public async Task<bool> SeedCategoriesAsync()
    {
        try
        {
            _logger.LogInformation("Seeding categories...");

            // Define categories inline since static data is removed
            var categories = new[]
            {
                new { Id = 1, Name = "70s Rock", Description = "Classic rock hits from the 1970s" },
                new { Id = 2, Name = "Metallica", Description = "Everything about the legendary metal band" },
                new { Id = 3, Name = "Guess the Guitar", Description = "Identify famous guitars and guitarists" },
                new { Id = 4, Name = "Album Covers", Description = "Recognize iconic album artwork" },
                new { Id = 5, Name = "Guess the Concert", Description = "Famous concerts and live performances" },
                new { Id = 6, Name = "80s Metal", Description = "Heavy metal hits from the 1980s" }
            };

            foreach (var category in categories)
            {
                var dbCategory = new RockRivalsCategory
                {
                    Id = category.Id,
                    Serial = category.Id, // Use same ID for serial
                    Title = category.Name, // Map Name to Title
                    Description = category.Description,
                    IsActive = 1, // Active by default
                    ParentId = null, // No parent categories
                    IsEnabled = 1, // Enabled by default
                    EntryDate = DateTime.Now,
                    EntryUser = "System", // Default entry user
                    EntryDateUtc = DateTime.UtcNow
                };

                await _rockRivalsService.InsertCategoryAsync(dbCategory.Title, dbCategory.Description, dbCategory.IsActive, dbCategory.ParentId ?? 0, dbCategory.IsEnabled, dbCategory.EntryUser);
                _logger.LogInformation($"Seeded category: {category.Name} (ID: {category.Id})");
            }

            _logger.LogInformation("Categories seeded successfully");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error seeding categories");
            return false;
        }
    }

    public async Task<bool> SeedQuestionsAsync()
    {
        try
        {
            _logger.LogInformation("Seeding questions and options...");

            // Since questions are already seeded and this is a large dataset,
            // we'll just check if questions exist rather than re-seeding them
            var existingQuestions = await _rockRivalsService.GetAllQuestionsAsync();
            
            if (existingQuestions.Rows.Count > 0)
            {
                _logger.LogInformation($"Questions already exist in database ({existingQuestions.Rows.Count} found), skipping seeding");
                return true;
            }

            _logger.LogWarning("No questions found in database. Manual seeding may be required.");
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking questions");
            return false;
        }
    }

    public async Task<bool> IsDataSeededAsync()
    {
        try
        {
            // Check if categories exist
            var categories = await _rockRivalsService.GetAllCategoriesAsync();
            if (categories.Rows.Count == 0)
            {
                _logger.LogInformation("No categories found in database");
                return false;
            }

            // Check if questions exist
            var questions = await _rockRivalsService.GetAllQuestionsAsync();
            if (questions.Rows.Count == 0)
            {
                _logger.LogInformation("No questions found in database");
                return false;
            }

            // Check if we have a reasonable amount of data
            if (categories.Rows.Count < 3)
            {
                _logger.LogInformation($"Expected at least 3 categories, found {categories.Rows.Count}");
                return false;
            }

            if (questions.Rows.Count < 10)
            {
                _logger.LogInformation($"Expected at least 10 questions, found {questions.Rows.Count}");
                return false;
            }

            _logger.LogInformation($"Data appears to be already seeded: {categories.Rows.Count} categories, {questions.Rows.Count} questions");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking if data is seeded");
            return false;
        }
    }
}
