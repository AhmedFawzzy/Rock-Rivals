namespace Rock_Rivals_BackEnd.Services.Interfaces;

public interface IGameStateMappingService
{
    Task InitializeAsync();
    int? GetStateIdByTitle(string title);
    string? GetStateTitleById(int id);
    string? GetStateDescriptionById(int id);
    int GetSelectingQuestionStateId();
    int GetAnsweringQuestionStateId();
    int GetQuestionSelectedStateId();
    int GetAnswerSubmittedStateId();
    int GetEvaluatingAnswerStateId();
    int GetShowingMessageStateId();
}

