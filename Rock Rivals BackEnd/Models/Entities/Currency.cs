using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class Currency
{
    [Key]
    public int Id { get; set; }
    
    [Required]
    [StringLength(512)]
    public string CurrencyCode { get; set; } = string.Empty;
    
    [Required]
    [StringLength(512)]
    public string Name { get; set; } = string.Empty;
    
    public bool IsBaseCurrency { get; set; }
}
