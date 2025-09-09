using Microsoft.AspNetCore.Mvc;
using Rock_Rivals_BackEnd.Services;
using Rock_Rivals_BackEnd.Services.Interfaces;

namespace Rock_Rivals_BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DataSeedingController : ControllerBase
{
    private readonly IDataSeedingService _dataSeedingService;
    private readonly ILogger<DataSeedingController> _logger;

    public DataSeedingController(IDataSeedingService dataSeedingService, ILogger<DataSeedingController> logger)
    {
        _dataSeedingService = dataSeedingService;
        _logger = logger;
    }

    /// <summary>
    /// Seeds all static data (categories, questions, and options) to the database
    /// </summary>
    /// <returns>Seeding result with details</returns>
    [HttpPost("seed-all")]
    public async Task<IActionResult> SeedAllData()
    {
        try
        {
            _logger.LogInformation("Data seeding request received");

            var result = await _dataSeedingService.SeedAllDataAsync();

            if (result)
            {
                _logger.LogInformation("Data seeding completed successfully");
                return Ok(new
                {
                    Success = true,
                    Message = "Data seeded successfully",
                    Timestamp = DateTime.UtcNow
                });
            }
            else
            {
                _logger.LogWarning("Data seeding failed");
                return BadRequest(new
                {
                    Success = false,
                    Message = "Data seeding failed. Check logs for details.",
                    Timestamp = DateTime.UtcNow
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during data seeding");
            return StatusCode(500, new
            {
                Success = false,
                Message = "Internal server error during data seeding",
                Error = ex.Message,
                Timestamp = DateTime.UtcNow
            });
        }
    }

    /// <summary>
    /// Seeds only categories to the database
    /// </summary>
    /// <returns>Seeding result</returns>
    [HttpPost("seed-categories")]
    public async Task<IActionResult> SeedCategories()
    {
        try
        {
            _logger.LogInformation("Category seeding request received");

            var result = await _dataSeedingService.SeedCategoriesAsync();

            if (result)
            {
                return Ok(new
                {
                    Success = true,
                    Message = "Categories seeded successfully",
                    Timestamp = DateTime.UtcNow
                });
            }
            else
            {
                return BadRequest(new
                {
                    Success = false,
                    Message = "Category seeding failed",
                    Timestamp = DateTime.UtcNow
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during category seeding");
            return StatusCode(500, new
            {
                Success = false,
                Message = "Internal server error during category seeding",
                Error = ex.Message,
                Timestamp = DateTime.UtcNow
            });
        }
    }

    /// <summary>
    /// Seeds only questions and options to the database
    /// </summary>
    /// <returns>Seeding result</returns>
    [HttpPost("seed-questions")]
    public async Task<IActionResult> SeedQuestions()
    {
        try
        {
            _logger.LogInformation("Question seeding request received");

            var result = await _dataSeedingService.SeedQuestionsAsync();

            if (result)
            {
                return Ok(new
                {
                    Success = true,
                    Message = "Questions seeded successfully",
                    Timestamp = DateTime.UtcNow
                });
            }
            else
            {
                return BadRequest(new
                {
                    Success = false,
                    Message = "Question seeding failed",
                    Timestamp = DateTime.UtcNow
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during question seeding");
            return StatusCode(500, new
            {
                Success = false,
                Message = "Internal server error during question seeding",
                Error = ex.Message,
                Timestamp = DateTime.UtcNow
            });
        }
    }

    /// <summary>
    /// Checks if data is already seeded in the database
    /// </summary>
    /// <returns>Seeding status</returns>
    [HttpGet("status")]
    public async Task<IActionResult> GetSeedingStatus()
    {
        try
        {
            var isSeeded = await _dataSeedingService.IsDataSeededAsync();

            return Ok(new
            {
                IsSeeded = isSeeded,
                Message = isSeeded ? "Data is already seeded" : "Data is not seeded",
                Timestamp = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking seeding status");
            return StatusCode(500, new
            {
                Success = false,
                Message = "Error checking seeding status",
                Error = ex.Message,
                Timestamp = DateTime.UtcNow
            });
        }
    }
}
