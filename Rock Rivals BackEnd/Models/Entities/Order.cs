using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class Order
{
    [Key]
    public int OrderId { get; set; }
    
    public int Serial { get; set; }
    
    [Required]
    public Guid OrderSid { get; set; }
    
    [StringLength(128)]
    public string? ProfileIntid { get; set; }
    
    [Required]
    public Guid ProfileId { get; set; }
    
    public Guid? SessionId { get; set; }
    
    public decimal TotalPrice { get; set; }
    
    public int OrderType { get; set; }
    
    public DateTime EntryDate { get; set; }
    
    public DateTime UpdateDate { get; set; }
    
    public DateTime? EntryDateUtc { get; set; }
    
    public DateTime? UpdateDateUtc { get; set; }
    
    public int CurrencyId { get; set; }
    
    [Required]
    public string ShippingName { get; set; } = string.Empty;
    
    [Required]
    public string ShippingFirstname { get; set; } = string.Empty;
    
    [Required]
    public string ShippingLastname { get; set; } = string.Empty;
    
    [Required]
    public string ShippingAddress { get; set; } = string.Empty;
    
    [Required]
    [StringLength(500)]
    public string ShippingCity { get; set; } = string.Empty;
    
    [Required]
    [StringLength(100)]
    public string AlternateEmail { get; set; } = string.Empty;
    
    [Required]
    [StringLength(50)]
    public string Phone { get; set; } = string.Empty;
    
    public int? ShippingCountryId { get; set; }
    
    public int IsProfileid { get; set; }
    
    public int IsInvoiced { get; set; }
    
    public int? RelatedOrder { get; set; }
    
    public int? IsProduct { get; set; }
    
    public int? IsRegisteredUser { get; set; }
    
    public int IsConfirmed { get; set; }
    
    public int IsReturnCompleted { get; set; }
    
    public DateTime? ConfirmationDate { get; set; }
    
    public int IsCancelled { get; set; }
    
    public int IsMobile { get; set; }
    
    public int ShippingCityId { get; set; }
    
    public Guid? ExternalId { get; set; }
    
    public DateTime? ConfirmationDateUtc { get; set; }
}
