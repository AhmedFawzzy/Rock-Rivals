using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class RockRivalsActiveGamePlayer
{
    [Key]
    public int Id { get; set; }
    
    public int Serial { get; set; }
    
    public int GameId { get; set; }
    
    public int PlayerId { get; set; }
    
    public int JoinOrder { get; set; }
    
    public int PlayerStatus { get; set; }
    
    public int Points { get; set; }
    
    public int QuestionsAnswered { get; set; }
    
    public int CorrectAnswers { get; set; }
    
    public int IsCurrentTurn { get; set; }
    
    public DateTime JoinedDate { get; set; }
    
    public DateTime? LeftDate { get; set; }
    
    [StringLength(50)]
    public string? PlayerName { get; set; }
}
