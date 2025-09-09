using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class RockRivalsQuestionOption
{
    [Key]
    public int Id { get; set; }
    
    public int Serial { get; set; }
    
    public int QuestionId { get; set; }
    
    [Required]
    [StringLength(500)]
    public string OptionText { get; set; } = string.Empty;
    
    public int IsCorrect { get; set; }
    
    public int OptionOrder { get; set; }
}
