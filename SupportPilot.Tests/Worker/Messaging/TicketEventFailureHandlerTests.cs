using SupportPilot.Worker.Messaging;

namespace SupportPilot.Tests.Worker.Messaging;

public sealed class TicketEventFailureHandlerTests
{
    private readonly TicketEventFailureHandler _handler = new();

    [Theory]
    [InlineData(0, TicketEventFailureAction.Retry)]
    [InlineData(1, TicketEventFailureAction.Retry)]
    [InlineData(2, TicketEventFailureAction.Retry)]
    [InlineData(3, TicketEventFailureAction.DeadLetter)]
    [InlineData(4, TicketEventFailureAction.DeadLetter)]
    public void GetAction_ReturnsExpectedAction(
        int retryCount,
        TicketEventFailureAction expected)
    {
        var result = _handler.GetAction(retryCount);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void GetAction_WhenRetryCountIsNegative_ThrowsException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => _handler.GetAction(-1));
    }
}
