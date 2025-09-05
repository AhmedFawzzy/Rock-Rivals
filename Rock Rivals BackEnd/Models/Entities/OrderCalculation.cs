using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class OrderCalculation
{
    [Key]
    public int OrderCalculationId { get; set; }
    
    public int Serial { get; set; }
    
    [Required]
    public Guid OrderCalculationSid { get; set; }
    
    public int OrderId { get; set; }
    
    [Required]
    public Guid OrderSid { get; set; }
    
    [Required]
    [StringLength(128)]
    public string ProfileId { get; set; } = string.Empty;
    
    public int? CouponId { get; set; }
    
    public int? GiftCardId { get; set; }
    
    public decimal? GiftCardAmount { get; set; }
    
    public int? WalletId { get; set; }
    
    public decimal? WalletDebitAmount { get; set; }
    
    public decimal Total { get; set; }
    
    public decimal ShippingPrice { get; set; }
    
    public decimal CouponDiscountPrice { get; set; }
    
    public decimal TaxableAmount { get; set; }
    
    public int PaymentMethod { get; set; }
    
    public decimal GrandTotal { get; set; }
    
    public int IsPaid { get; set; }
    
    public DateTime? PaymentDate { get; set; }
    
    public int IsTax { get; set; }
    
    public int VatPercentage { get; set; }
    
    public decimal VatAmount { get; set; }
    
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
    
    public int? IsEmailSent { get; set; }
    
    public DateTime EntryDate { get; set; }
    
    public DateTime UpdateDate { get; set; }
    
    public DateTime EntryDateUtc { get; set; }
    
    [StringLength(128)]
    public string? EntryProfileId { get; set; }
    
    [StringLength(128)]
    public string? UpdateProfileId { get; set; }
    
    public decimal CashOnDeliveryAmount { get; set; }
    
    public int IsCashOnDelivery { get; set; }
    
    [StringLength(128)]
    public string? TransactionId { get; set; }
    
    [StringLength(256)]
    public string? PaymentGatewayOrderId { get; set; }
    
    [StringLength(256)]
    public string? PaymentGatewayLink { get; set; }
    
    [StringLength(50)]
    public string? PlayerId { get; set; }
    
    [StringLength(50)]
    public string? DeviceId { get; set; }
    
    [StringLength(50)]
    public string? DeviceType { get; set; }
    
    public DateTime? PaymentDateUtc { get; set; }
}
