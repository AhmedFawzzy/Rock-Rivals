using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class RockRivalsCategory
{
    [Key]
    public int Id { get; set; }
    
    public int Serial { get; set; }
    
    [Required]
    [StringLength(255)]
    public string Title { get; set; } = string.Empty;
    
    [StringLength(255)]
    public string? Description { get; set; }
    
    public int IsActive { get; set; }
    
    public int? ParentId { get; set; }
    
    public int IsEnabled { get; set; }
    
    public DateTime EntryDate { get; set; }
    
    [Required]
    [StringLength(128)]
    public string EntryUser { get; set; } = string.Empty;
    
    public DateTime? UpdateDate { get; set; }
    
    [StringLength(128)]
    public string? UpdateUser { get; set; }
    
    public DateTime EntryDateUtc { get; set; }
    
    public DateTime? UpdateDateUtc { get; set; }
    
    [StringLength(255)]
    public string? ImageFileName { get; set; }
}
