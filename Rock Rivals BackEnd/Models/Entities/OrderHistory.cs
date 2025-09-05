using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class OrderHistory
{
    [Key]
    public int Id { get; set; }
    
    public int OrderId { get; set; }
    
    [Required]
    public string DescriptionShort { get; set; } = string.Empty;
    
    [Required]
    public string DescriptionLong { get; set; } = string.Empty;
    
    [Required]
    public string BeforeChange { get; set; } = string.Empty;
    
    [Required]
    public string AfterChange { get; set; } = string.Empty;
    
    public int ActionInt { get; set; }
    
    [Required]
    [StringLength(256)]
    public string ActionText { get; set; } = string.Empty;
    
    public DateTime EntryTime { get; set; }
    
    public DateTime? EntryDateUtc { get; set; }
    
    [StringLength(256)]
    public string? ActionUserSid { get; set; }
    
    [StringLength(128)]
    public string? ActionUserId { get; set; }
}
