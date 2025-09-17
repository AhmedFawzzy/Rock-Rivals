using Microsoft.AspNetCore.Mvc;
using Rock_Rivals_BackEnd.Models.DTOs;
using Rock_Rivals_BackEnd.Services.Interfaces;

namespace Rock_Rivals_BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CategoryController : ControllerBase
{
    private readonly IQuestionService _questionService;
    private readonly IConfiguration _configuration;

    public CategoryController(IQuestionService questionService, IConfiguration configuration)
    {
        _questionService = questionService;
        _configuration = configuration;
    }

    private string GetImageUrl(string? imageFileName)
    {
        if (string.IsNullOrEmpty(imageFileName))
            return string.Empty;
        
        var baseUrl = _configuration["BaseUrl"] ?? Request.Scheme + "://" + Request.Host;
        return $"{baseUrl}/images/categories/{imageFileName}";
    }

    [HttpGet]
    public async Task<ActionResult<List<CategoryDto>>> GetAllCategories()
    {
        try
        {
            var categories = await _questionService.GetAllCategoriesAsync();
            var categoryDtos = new List<CategoryDto>();

            foreach (var category in categories)
            {
                var questions = await _questionService.GetQuestionsByCategoryAsync(category.Id);
                categoryDtos.Add(new CategoryDto
                {
                    Id = category.Id,
                    Name = category.Name,
                    Description = category.Description,
                    QuestionCount = questions.Count,
                    ImageFileName = category.ImageFileName,
                    ImageUrl = GetImageUrl(category.ImageFileName)
                });
            }

            return Ok(categoryDtos);
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("{categoryId}")]
    public async Task<ActionResult<CategoryDto>> GetCategory(int categoryId)
    {
        try
        {
            var category = await _questionService.GetCategoryByIdAsync(categoryId);
            if (category == null)
            {
                return NotFound(new { error = "Category not found" });
            }

            var questions = await _questionService.GetQuestionsByCategoryAsync(category.Id);
            var categoryDto = new CategoryDto
            {
                Id = category.Id,
                Name = category.Name,
                Description = category.Description,
                QuestionCount = questions.Count,
                ImageFileName = category.ImageFileName,
                ImageUrl = GetImageUrl(category.ImageFileName)
            };

            return Ok(categoryDto);
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("{categoryId}/questions")]
    public async Task<ActionResult<List<QuestionDto>>> GetCategoryQuestions(int categoryId, [FromQuery] string? gameCode = null)
    {
        try
        {
            var questions = await _questionService.GetQuestionsByCategoryAsync(categoryId);
            var questionDtos = questions.Select(q => new QuestionDto
            {
                Id = q.Id,
                CategoryId = q.CategoryId,
                Question = q.Question,
                Answers = q.Answers.Select((a, index) => new AnswerDto
                {
                    Index = index,
                    Text = a.Text
                }).ToList(),
                Points = q.Points,
                IsUsed = !string.IsNullOrEmpty(gameCode) && _questionService.IsQuestionUsed(q.Id, gameCode)
            }).ToList();

            return Ok(questionDtos);
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("{categoryId}/upload-image")]
    public async Task<ActionResult> UploadCategoryImage(int categoryId, IFormFile imageFile)
    {
        try
        {
            if (imageFile == null || imageFile.Length == 0)
            {
                return BadRequest(new { error = "No image file provided" });
            }

            // Validate file type
            var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
            var fileExtension = Path.GetExtension(imageFile.FileName).ToLowerInvariant();
            
            if (!allowedExtensions.Contains(fileExtension))
            {
                return BadRequest(new { error = "Invalid file type. Only JPG, PNG, GIF, and WebP files are allowed." });
            }

            // Validate file size (max 5MB)
            if (imageFile.Length > 5 * 1024 * 1024)
            {
                return BadRequest(new { error = "File size exceeds 5MB limit." });
            }

            // Check if category exists
            var category = await _questionService.GetCategoryByIdAsync(categoryId);
            if (category == null)
            {
                return NotFound(new { error = "Category not found" });
            }

            // Generate unique filename
            var fileName = $"category_{categoryId}_{Guid.NewGuid()}{fileExtension}";
            var filePath = Path.Combine("wwwroot", "images", "categories", fileName);

            // Ensure directory exists
            var directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            // Save file
            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await imageFile.CopyToAsync(stream);
            }

            // TODO: Update category in database with new image filename
            // For now, we'll return success with the filename and URL
            var imageUrl = GetImageUrl(fileName);

            return Ok(new
            {
                message = "Image uploaded successfully",
                fileName = fileName,
                imageUrl = imageUrl,
                categoryId = categoryId
            });
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpDelete("{categoryId}/image")]
    public async Task<ActionResult> DeleteCategoryImage(int categoryId)
    {
        try
        {
            var category = await _questionService.GetCategoryByIdAsync(categoryId);
            if (category == null)
            {
                return NotFound(new { error = "Category not found" });
            }

            if (string.IsNullOrEmpty(category.ImageFileName))
            {
                return BadRequest(new { error = "Category has no image to delete" });
            }

            // Delete file from filesystem
            var filePath = Path.Combine("wwwroot", "images", "categories", category.ImageFileName);
            if (System.IO.File.Exists(filePath))
            {
                System.IO.File.Delete(filePath);
            }

            // TODO: Update category in database to remove image filename
            
            return Ok(new { message = "Image deleted successfully" });
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }
} 