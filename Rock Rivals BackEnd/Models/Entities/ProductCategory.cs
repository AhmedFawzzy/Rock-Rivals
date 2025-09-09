using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class ProductCategory
{
    [Key]
    public int Id { get; set; }
    
    public int Serial { get; set; }
    
    public int ProductId { get; set; }
    
    public int CategoryId { get; set; }
    
    public DateTime EntryDate { get; set; }
    
    [Required]
    [StringLength(128)]
    public string EntryUser { get; set; } = string.Empty;
}
