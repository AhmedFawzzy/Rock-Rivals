using Rock_Rivals_BackEnd.Services;

namespace Rock_Rivals_BackEnd.Services.Interfaces;

public interface ITimerService : IDisposable
{
    Task StartQuestionSelectionTimer(string gameCode, string playerId, int seconds = 60);
    Task StartAnswerTimer(string gameCode, string playerId, int seconds = 15);
    Task CancelTimer(string gameCode, string playerId, TimerType timerType);
    Task CancelAllTimers(string gameCode);
}
