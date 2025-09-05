using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class SystemParameterHeader
{
    [Key]
    public int HeaderId { get; set; }
    
    [Required]
    [StringLength(100)]
    public string Header { get; set; } = string.Empty;
    
    [Required]
    [StringLength(256)]
    public string Description { get; set; } = string.Empty;
}
