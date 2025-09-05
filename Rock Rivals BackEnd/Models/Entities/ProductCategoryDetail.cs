using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class ProductCategoryDetail
{
    [Key]
    public int Id { get; set; }
    
    public int ParentId { get; set; }
    
    [Required]
    [StringLength(200)]
    public string CategoryEn { get; set; } = string.Empty;
    
    [Required]
    [StringLength(200)]
    public string CategoryAr { get; set; } = string.Empty;
    
    [Required]
    public string DescriptionEn { get; set; } = string.Empty;
    
    [Required]
    public string DescriptionAr { get; set; } = string.Empty;
    
    [Required]
    [StringLength(50)]
    public string ListBannerImgEn { get; set; } = string.Empty;
    
    [Required]
    [StringLength(50)]
    public string ListBannerImgAr { get; set; } = string.Empty;
    
    [Required]
    [StringLength(50)]
    public string PageBannerImgEn { get; set; } = string.Empty;
    
    [Required]
    [StringLength(50)]
    public string PageBannerImgAr { get; set; } = string.Empty;
    
    [Required]
    [StringLength(500)]
    public string CategoryurlEn { get; set; } = string.Empty;
    
    [Required]
    [StringLength(500)]
    public string CategoryurlAr { get; set; } = string.Empty;
    
    [Required]
    public string LogoFile { get; set; } = string.Empty;
    
    [Required]
    public string IconFile { get; set; } = string.Empty;
    
    public int CategoryIsEnable { get; set; }
    
    public int IsSystem { get; set; }
}
