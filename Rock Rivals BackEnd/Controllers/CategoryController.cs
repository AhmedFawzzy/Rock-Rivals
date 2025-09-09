using Microsoft.AspNetCore.Mvc;
using Rock_Rivals_BackEnd.Models.DTOs;
using Rock_Rivals_BackEnd.Services.Interfaces;

namespace Rock_Rivals_BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CategoryController : ControllerBase
{
    private readonly IQuestionService _questionService;

    public CategoryController(IQuestionService questionService)
    {
        _questionService = questionService;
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
                    QuestionCount = questions.Count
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
                QuestionCount = questions.Count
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
} 