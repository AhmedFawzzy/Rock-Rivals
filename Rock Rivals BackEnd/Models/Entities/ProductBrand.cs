using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class ProductBrand
{
    [Key]
    public int Id { get; set; }
    
    [Required]
    [StringLength(500)]
    public string TitleEn { get; set; } = string.Empty;
    
    [Required]
    [StringLength(500)]
    public string TitleAr { get; set; } = string.Empty;
    
    [Required]
    public string DescriptionEn { get; set; } = string.Empty;
    
    [Required]
    public string DescriptionAr { get; set; } = string.Empty;
    
    [Required]
    [StringLength(100)]
    public string FabricEn { get; set; } = string.Empty;
    
    [Required]
    [StringLength(100)]
    public string FabricAr { get; set; } = string.Empty;
    
    [Required]
    [StringLength(50)]
    public string FileName { get; set; } = string.Empty;
    
    public int IsHomepage { get; set; }
    
    public bool? IsOfferApplied { get; set; }
    
    public float? OfferPercentage { get; set; }
    
    public int IncludeInSync { get; set; }
}
