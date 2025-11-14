namespace Rock_Rivals_BackEnd.Services.Interfaces;

public interface ITimerMappingService
{
    Task InitializeAsync();
    int? GetDurationByStateId(int stateId);
    int GetQuestionSelectionDuration();
    int GetAnswerPhaseDuration();
    int GetReadingTimeDuration();
    int GetUIFeedbackDelay();
    int GetQuestionEndDelay();
    int GetAutoStartTimerDuration();
}

