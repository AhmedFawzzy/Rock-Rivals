using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class ProductColor
{
    [Key]
    public int Id { get; set; }
    
    [Required]
    [StringLength(256)]
    public string ColorTitleEn { get; set; } = string.Empty;
    
    [Required]
    [StringLength(256)]
    public string ColorTitleAr { get; set; } = string.Empty;
    
    [Required]
    [StringLength(50)]
    public string BtCode { get; set; } = string.Empty;
    
    [Required]
    [StringLength(50)]
    public string ColorIcon { get; set; } = string.Empty;
}
