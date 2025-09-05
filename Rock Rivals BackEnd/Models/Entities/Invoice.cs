using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class Invoice
{
    [Key]
    public int InvoiceId { get; set; }
    
    public int Serial { get; set; }
    
    [Required]
    public Guid InvoiceSid { get; set; }
    
    [Required]
    [StringLength(128)]
    public string ProfileId { get; set; } = string.Empty;
    
    [Required]
    public Guid ProfileSid { get; set; }
    
    public int OrderId { get; set; }
    
    [Required]
    public Guid OrderSid { get; set; }
    
    public int? CouponId { get; set; }
    
    public int? GiftCardId { get; set; }
    
    public decimal? GiftCardAmount { get; set; }
    
    public int? WalletId { get; set; }
    
    public decimal? WalletDebitAmount { get; set; }
    
    public decimal Total { get; set; }
    
    public decimal TotalDiscount { get; set; }
    
    [Required]
    [StringLength(150)]
    public string ShippingMethod { get; set; } = string.Empty;
    
    public decimal ShippingPrice { get; set; }
    
    public decimal CouponDiscountPrice { get; set; }
    
    public decimal OtherCosts { get; set; }
    
    [Required]
    [StringLength(250)]
    public string OtherCostsDetails { get; set; } = string.Empty;
    
    public decimal? OriginalGrandTotal { get; set; }
    
    public decimal TaxableAmount { get; set; }
    
    public decimal GrandTotal { get; set; }
    
    public int IsPaid { get; set; }
    
    public int PaymentMethod { get; set; }
    
    public DateTime? PaymentDate { get; set; }
    
    [StringLength(250)]
    public string? ShippingAddress { get; set; }
    
    public int? ShippingCountry { get; set; }
    
    public DateTime EntryDate { get; set; }
    
    public DateTime UpdateDate { get; set; }
    
    public DateTime? EntryDateUtc { get; set; }
    
    public DateTime? UpdateDateUtc { get; set; }
    
    [StringLength(128)]
    public string? EntryProfileid { get; set; }
    
    public Guid? EntryProfileId { get; set; }
    
    [StringLength(128)]
    public string? UpdateProfileid { get; set; }
    
    public Guid? UpdateProfileId { get; set; }
    
    public int IsRefund { get; set; }
    
    public decimal RefundAmount { get; set; }
    
    public int? IsReverseSerial { get; set; }
    
    public decimal ConvertionCharge { get; set; }
    
    public int CurrencyId { get; set; }
    
    public int ShippingStatusId { get; set; }
    
    public int? ShippingCompanyId { get; set; }
    
    [Required]
    [StringLength(50)]
    public string TrackingNo { get; set; } = string.Empty;
    
    public int IsQuantityDeducted { get; set; }
    
    public int IsEmailSent { get; set; }
    
    public int? RelatedInvoice { get; set; }
    
    public int? RelatedOrder { get; set; }
    
    public int IsTax { get; set; }
    
    public int VatPercentage { get; set; }
    
    public decimal VatAmount { get; set; }
    
    public decimal CashOnDeliveryAmount { get; set; }
    
    public int IsCashOnDelivery { get; set; }
    
    public int IsMobile { get; set; }
}
