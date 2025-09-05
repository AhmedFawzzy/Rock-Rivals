using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class RockRivalsActiveGameCategory
{
    [Key]
    public int Id { get; set; }
    
    public int Serial { get; set; }
    
    public int GameId { get; set; }
    
    public int CategoryId { get; set; }
}
