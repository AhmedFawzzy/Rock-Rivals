using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class RockRivalsTimerSummary
{
    [Key]
    public int Id { get; set; }
    
    public int Serial { get; set; }
    
    public int StateId { get; set; }
    
    [Required]
    [StringLength(50)]
    public string TimerType { get; set; } = string.Empty;
    
    public int Duration { get; set; }
    
    [Required]
    [StringLength(100)]
    public string TimeoutAction { get; set; } = string.Empty;
    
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
