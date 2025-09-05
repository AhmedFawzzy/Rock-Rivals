using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class RockRivalsGameRound
{
    [Key]
    public int Id { get; set; }
    
    public int Serial { get; set; }
    
    public int? GameId { get; set; }
    
    public int? Points { get; set; }
    
    public int? IsAnswered { get; set; }
    
    public int? IsCorrect { get; set; }
    
    public int? TurnPlayerId { get; set; }
    
    public int? NextPlayerId { get; set; }
    
    public DateTime? CreatedAt { get; set; }
}
