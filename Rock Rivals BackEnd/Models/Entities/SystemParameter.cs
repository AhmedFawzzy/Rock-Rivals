using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class SystemParameter
{
    [Key]
    public int ParameterId { get; set; }
    
    [Key]
    public int HeaderId { get; set; }
    
    [Required]
    [StringLength(50)]
    public string ParameterName { get; set; } = string.Empty;
    
    [Required]
    [StringLength(1024)]
    public string ParameterValue { get; set; } = string.Empty;
    
    [Required]
    [StringLength(50)]
    public string DataType { get; set; } = string.Empty;
}
