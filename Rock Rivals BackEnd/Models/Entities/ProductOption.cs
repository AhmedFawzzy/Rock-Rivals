using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class ProductOption
{
    [Key]
    public int Id { get; set; }
    
    [Required]
    [StringLength(50)]
    public string OptionText { get; set; } = string.Empty;
    
    [Required]
    [StringLength(50)]
    public string OptionTextAr { get; set; } = string.Empty;
    
    public int OptionId { get; set; }
    
    [Required]
    [StringLength(50)]
    public string OptionValue { get; set; } = string.Empty;
    
    [Required]
    [StringLength(50)]
    public string OptionValueAr { get; set; } = string.Empty;
    
    public int ProductId { get; set; }
    
    public int TypeId { get; set; }
    
    public int IsColor { get; set; }
    
    public string? AuxData { get; set; }
}
