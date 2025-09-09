using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class AspNetUserRole
{
    [Key]
    [StringLength(128)]
    public string UserId { get; set; } = string.Empty;
    
    [Key]
    [StringLength(128)]
    public string RoleId { get; set; } = string.Empty;
}
