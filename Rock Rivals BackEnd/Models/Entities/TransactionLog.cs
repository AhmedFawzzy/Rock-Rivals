using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class TransactionLog
{
    [Key]
    public long Id { get; set; }
    
    public int OrderId { get; set; }
    
    public int InvoiceId { get; set; }
    
    [Required]
    public string DescriptionShort { get; set; } = string.Empty;
    
    [Required]
    public string DescriptionLong { get; set; } = string.Empty;
    
    public decimal? TotalAmount { get; set; }
    
    public int? MethodOfPayment { get; set; }
    
    public int? IsPaid { get; set; }
    
    [Required]
    public string BeforeChange { get; set; } = string.Empty;
    
    public string? AfterChange { get; set; }
    
    public int ActionInt { get; set; }
    
    [Required]
    [StringLength(256)]
    public string ActionText { get; set; } = string.Empty;
    
    public DateTime EntryTime { get; set; }
    
    public Guid? ActionUserSid { get; set; }
    
    [StringLength(128)]
    public string? ActionUserId { get; set; }
    
    public string? ProfileDetails { get; set; }
}
