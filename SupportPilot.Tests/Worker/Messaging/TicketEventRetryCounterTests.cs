using RabbitMQ.Client;
using SupportPilot.Worker.Messaging;

namespace SupportPilot.Tests.Worker.Messaging;

public sealed class TicketEventRetryCounterTests
{
    private const string MainQueue =
        "supportpilot.ticket.created.v2";

    [Fact]
    public void GetRetryCount_WhenHeadersAreNull_ReturnsZero()
    {
        var properties = new BasicProperties
        {
            Headers = null
        };

        var result =
            TicketEventRetryCounter.GetRetryCount(properties);

        Assert.Equal(0, result);
    }

    [Fact]
    public void GetRetryCount_WhenXDeathHeaderIsMissing_ReturnsZero()
    {
        var properties = new BasicProperties
        {
            Headers = new Dictionary<string, object?>()
        };

        var result =
            TicketEventRetryCounter.GetRetryCount(properties);

        Assert.Equal(0, result);
    }

    [Fact]
    public void GetRetryCount_WhenDeathQueueMatches_ReturnsCount()
    {
        var properties = CreateProperties(
            MainQueue,
            2L);

        var result =
            TicketEventRetryCounter.GetRetryCount(properties);

        Assert.Equal(2, result);
    }

    [Fact]
    public void GetRetryCount_WhenDeathQueueDoesNotMatch_ReturnsZero()
    {
        var properties = CreateProperties(
            "supportpilot.other.queue",
            3L);

        var result =
            TicketEventRetryCounter.GetRetryCount(properties);

        Assert.Equal(0, result);
    }

    [Fact]
    public void GetRetryCount_WhenDeathCountIsMissing_ReturnsZero()
    {
        var deathEntry = new Dictionary<string, object>
        {
            ["queue"] = System.Text.Encoding.UTF8.GetBytes(MainQueue)
        };

        var properties = CreateProperties(deathEntry);

        var result =
            TicketEventRetryCounter.GetRetryCount(properties);

        Assert.Equal(0, result);
    }

    [Fact]
    public void GetRetryCount_WhenDeathCountIsLong_ConvertsCorrectly()
    {
        var properties = CreateProperties(
            MainQueue,
            3L);

        var result =
            TicketEventRetryCounter.GetRetryCount(properties);

        Assert.Equal(3, result);
    }

    private static BasicProperties CreateProperties(
        string queueName,
        long count)
    {
        var deathEntry = new Dictionary<string, object>
        {
            ["queue"] =
                System.Text.Encoding.UTF8.GetBytes(queueName),
            ["count"] = count
        };

        return CreateProperties(deathEntry);
    }

    private static BasicProperties CreateProperties(
        Dictionary<string, object> deathEntry)
    {
        return new BasicProperties
        {
            Headers = new Dictionary<string, object?>
            {
                ["x-death"] = new List<object>
                {
                    deathEntry
                }
            }
        };
    }
}
