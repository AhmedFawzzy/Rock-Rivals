using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class AspNetRole
{
    [Key]
    [StringLength(128)]
    public string Id { get; set; } = string.Empty;
    
    [Required]
    [StringLength(256)]
    public string Name { get; set; } = string.Empty;
}
