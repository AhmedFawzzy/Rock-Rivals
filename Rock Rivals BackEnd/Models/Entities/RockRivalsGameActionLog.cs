using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class RockRivalsGameActionLog
{
    [Key]
    public int Id { get; set; }
    
    public int? GameId { get; set; }
    
    [Required]
    [StringLength(128)]
    public string Action { get; set; } = string.Empty;
    
    [Required]
    [StringLength(265)]
    public string Details { get; set; } = string.Empty;
    
    public DateTime? CreatedAt { get; set; }
}
