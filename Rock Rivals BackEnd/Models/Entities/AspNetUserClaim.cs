using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class AspNetUserClaim
{
    [Key]
    public int Id { get; set; }
    
    [Required]
    [StringLength(128)]
    public string UserId { get; set; } = string.Empty;
    
    public string? ClaimType { get; set; }
    
    public string? ClaimValue { get; set; }
}
