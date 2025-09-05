using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class RockRivalsActiveGame
{
    [Key]
    public int Id { get; set; }
    
    public int Serial { get; set; }
    
    [Required]
    [StringLength(10)]
    public string Code { get; set; } = string.Empty;
    
    [Required]
    [StringLength(255)]
    public string Title { get; set; } = string.Empty;
    
    public int Type { get; set; }
    
    public int CurrentState { get; set; }
    
    public int CreatorPlayerId { get; set; }
    
    public int StartTimerSeconds { get; set; }
    
    public int QuestionTimerSeconds { get; set; }
    
    public int AnswerTimerSeconds { get; set; }
    
    public int MessageDisplaySeconds { get; set; }
    
    [StringLength(45)]
    public string? IpAddress { get; set; }
    
    public int IsActive { get; set; }
    
    public int IsCompleted { get; set; }
    
    public DateTime? StartedAt { get; set; }
    
    public DateTime? CompletedAt { get; set; }
    
    public DateTime EntryDate { get; set; }
    
    public DateTime? UpdateDate { get; set; }
    
    public DateTime EntryDateUtc { get; set; }
    
    public DateTime? UpdateDateUtc { get; set; }
}
