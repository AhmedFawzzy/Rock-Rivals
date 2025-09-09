using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class RockRivalsQuestion
{
    [Key]
    public int Id { get; set; }
    
    public int Serial { get; set; }
    
    public int CategoryId { get; set; }
    
    [Required]
    [StringLength(255)]
    public string Title { get; set; } = string.Empty;
    
    public int? Points { get; set; }
    
    [Required]
    [StringLength(255)]
    public string CorrectAnswer { get; set; } = string.Empty;
    
    public int DifficultyLevel { get; set; }
    
    public int IsActive { get; set; }
    
    public DateTime EntryDate { get; set; }
    
    [Required]
    [StringLength(50)]
    public string EntryUser { get; set; } = string.Empty;
    
    public DateTime? UpdateDate { get; set; }
    
    [StringLength(50)]
    public string? UpdateUser { get; set; }
    
    public DateTime EntryDateUtc { get; set; }
    
    public DateTime? UpdateDateUtc { get; set; }
}
