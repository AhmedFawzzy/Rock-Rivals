using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class Product
{
    [Key]
    public int Id { get; set; }
    
    [Required]
    public Guid Sid { get; set; }
    
    public int ExternalId { get; set; }
    
    public int? CategoryId { get; set; }
    
    public int SubCategoryId { get; set; }
    
    [Required]
    [StringLength(300)]
    public string ProductNameEn { get; set; } = string.Empty;
    
    [StringLength(300)]
    public string? ProductNameAr { get; set; }
    
    public string? DescriptionEn { get; set; }
    
    public string? DesctextEn { get; set; }
    
    public string? DescriptionAr { get; set; }
    
    public string? DesctextAr { get; set; }
    
    public int? FaqId { get; set; }
    
    public int? Weight { get; set; }
    
    public int? PaymentpolicyId { get; set; }
    
    [StringLength(50)]
    public string? ImgFile { get; set; }
    
    public int? IsFeatured { get; set; }
    
    public int? ItemOrder { get; set; }
    
    public int? IsSold { get; set; }
    
    public DateTime? EntryDate { get; set; }
    
    public DateTime? UpdateDate { get; set; }
    
    [Required]
    public Guid UserUpdated { get; set; }
    
    [Required]
    public Guid UserEntered { get; set; }
    
    public int? IsDelete { get; set; }
    
    public int? IsVisible { get; set; }
    
    public int? BrandId { get; set; }
    
    public string? ProducturlEn { get; set; }
    
    public string? ProducturlAr { get; set; }
    
    public string? IsOffer { get; set; }
    
    public int? ShippingPolicyId { get; set; }
    
    public int? WarrantyPolicyId { get; set; }
    
    public int IsComplete { get; set; }
    
    public int IsOptionsAvailable { get; set; }
    
    public int IsRichtextEditor { get; set; }
    
    public int IsNotifyOutofstock { get; set; }
    
    [Required]
    public string MetaTitleEn { get; set; } = string.Empty;
    
    [Required]
    public string MetaTitleAr { get; set; } = string.Empty;
    
    [Required]
    public string MetaDescriptionEn { get; set; } = string.Empty;
    
    [Required]
    public string MetaDescriptionAr { get; set; } = string.Empty;
    
    [Required]
    public string MetaKeywordEn { get; set; } = string.Empty;
    
    [Required]
    public string MetaKeywordAr { get; set; } = string.Empty;
    
    public string? VideoUrl { get; set; }
    
    public int ReviewCount { get; set; }
    
    public decimal AverageRating { get; set; }
    
    public int IsMen { get; set; }
    
    public int IsWomen { get; set; }
    
    public int PriceExclude { get; set; }
    
    public int QuantityExclude { get; set; }
}
