using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class RockRivalsGamePlayerAnswer
{
    [Key]
    public int Id { get; set; }
    
    public int Serial { get; set; }
    
    public int GameId { get; set; }
    
    public int PlayerId { get; set; }
    
    public int QuestionId { get; set; }
    
    public int? SelectedOptionId { get; set; }
    
    public int IsCorrect { get; set; }
    
    public int Points { get; set; }
    
    public int TimeTakenSeconds { get; set; }
    
    public DateTime AnswerDate { get; set; }
}
