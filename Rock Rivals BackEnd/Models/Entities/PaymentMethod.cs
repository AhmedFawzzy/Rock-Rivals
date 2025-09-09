using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class PaymentMethod
{
    [Key]
    public int PaymentMethodId { get; set; }
    
    public int Serial { get; set; }
    
    [Required]
    [StringLength(256)]
    public string PaymentMethodName { get; set; } = string.Empty;
    
    [StringLength(250)]
    public string? PaymentMethodAr { get; set; }
    
    public int IsActive { get; set; }
}
