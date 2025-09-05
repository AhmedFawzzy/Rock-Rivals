using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class RockRivalsActiveGameQuestion
{
    [Key]
    public int Id { get; set; }
    
    public int Serial { get; set; }
    
    public int GameId { get; set; }
    
    public int QuestionId { get; set; }
    
    public int IsSelected { get; set; }
    
    public int? SelectedByPlayerId { get; set; }
    
    public DateTime? SelectedDate { get; set; }
}
