namespace SupportPilot.Worker.Messaging;

public enum TicketEventFailureAction
{
    Retry,
    DeadLetter
}

public sealed class TicketEventFailureHandler
{
    private const int MaxRetries = 3;

    public TicketEventFailureAction GetAction(int retryCount)
    {
        if (retryCount < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(retryCount));
        }

        return retryCount >= MaxRetries
            ? TicketEventFailureAction.DeadLetter
            : TicketEventFailureAction.Retry;
    }
}