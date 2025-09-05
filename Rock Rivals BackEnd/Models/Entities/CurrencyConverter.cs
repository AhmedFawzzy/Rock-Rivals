using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class CurrencyConverter
{
    [Key]
    public int Id { get; set; }
    
    [StringLength(50)]
    public string? CurrencyNameEn { get; set; }
    
    [StringLength(50)]
    public string? CurrencyNameAr { get; set; }
    
    [StringLength(150)]
    public string? DetailsEn { get; set; }
    
    [StringLength(150)]
    public string? DetailsAr { get; set; }
    
    public decimal? Rate { get; set; }
    
    [StringLength(50)]
    public string? FlagIcon { get; set; }
    
    public int IsBaseCurrency { get; set; }
}
