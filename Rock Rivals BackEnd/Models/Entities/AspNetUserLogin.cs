using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class AspNetUserLogin
{
    [Key]
    [StringLength(128)]
    public string LoginProvider { get; set; } = string.Empty;
    
    [Key]
    [StringLength(128)]
    public string ProviderKey { get; set; } = string.Empty;
    
    [Key]
    [StringLength(128)]
    public string UserId { get; set; } = string.Empty;
}
