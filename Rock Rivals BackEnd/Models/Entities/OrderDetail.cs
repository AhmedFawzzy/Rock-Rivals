using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class OrderDetail
{
    [Key]
    public int Id { get; set; }
    
    [Required]
    public Guid Sid { get; set; }
    
    public int OrderId { get; set; }
    
    [Required]
    public Guid OrderSid { get; set; }
    
    public int Serial { get; set; }
    
    public int ItemId { get; set; }
    
    [Required]
    public Guid ItemSid { get; set; }
    
    public int ItemCategoryId { get; set; }
    
    public decimal ItemUnitPrice { get; set; }
    
    public int Quantity { get; set; }
    
    public decimal TotalPrice { get; set; }
    
    public float DiscountPercentage { get; set; }
    
    public decimal Discount { get; set; }
    
    public decimal GrandTotal { get; set; }
    
    public DateTime EntryDate { get; set; }
    
    public DateTime UpdateDate { get; set; }
    
    public int InventoryId { get; set; }
    
    public int IsStockout { get; set; }
    
    public int IsReverse { get; set; }
    
    public int IsReverseSerial { get; set; }
    
    public int CancelQuantity { get; set; }
    
    public string? ProductDetails { get; set; }
    
    public string? AdditionalComment { get; set; }
}
