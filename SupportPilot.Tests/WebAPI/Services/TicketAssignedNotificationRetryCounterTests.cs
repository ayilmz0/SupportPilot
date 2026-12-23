using System.Text;
using RabbitMQ.Client;
using SupportPilot.WebAPI.Services;
using Xunit;

namespace SupportPilot.Tests.WebAPI.Services;

public sealed class TicketAssignedNotificationRetryCounterTests
{
    private const string MainQueue =
        "supportpilot.ticket.assigned.notifications";

    [Fact]
    public void GetRetryCount_WhenHeadersAreNull_ShouldReturnZero()
    {
        var properties = new BasicProperties();

        var result =
            TicketAssignedNotificationRetryCounter.GetRetryCount(
                properties);

        Assert.Equal(0, result);
    }

    [Fact]
    public void GetRetryCount_WhenXDeathHeaderIsMissing_ShouldReturnZero()
    {
        var properties = new BasicProperties
        {
            Headers = new Dictionary<string, object?>()
        };

        var result =
            TicketAssignedNotificationRetryCounter.GetRetryCount(
                properties);

        Assert.Equal(0, result);
    }

    [Fact]
    public void GetRetryCount_WhenMainQueueDeathExists_ShouldReturnCount()
    {
        var properties = CreateProperties(
            CreateDeathEntry(MainQueue, 2));

        var result =
            TicketAssignedNotificationRetryCounter.GetRetryCount(
                properties);

        Assert.Equal(2, result);
    }

    [Fact]
    public void GetRetryCount_WhenOnlyAnotherQueueExists_ShouldReturnZero()
    {
        var properties = CreateProperties(
            CreateDeathEntry("another.queue", 3));

        var result =
            TicketAssignedNotificationRetryCounter.GetRetryCount(
                properties);

        Assert.Equal(0, result);
    }

    [Fact]
    public void GetRetryCount_WhenMultipleQueuesExist_ShouldUseMainQueueCount()
    {
        var properties = CreateProperties(
            CreateDeathEntry("another.queue", 5),
            CreateDeathEntry(MainQueue, 3));

        var result =
            TicketAssignedNotificationRetryCounter.GetRetryCount(
                properties);

        Assert.Equal(3, result);
    }

    [Fact]
    public void GetRetryCount_WhenCountIsMissing_ShouldReturnZero()
    {
        var properties = CreateProperties(
            new Dictionary<string, object>
            {
                ["queue"] = Encoding.UTF8.GetBytes(MainQueue)
            });

        var result =
            TicketAssignedNotificationRetryCounter.GetRetryCount(
                properties);

        Assert.Equal(0, result);
    }

    [Fact]
    public void GetRetryCount_WhenCountIsNotNumeric_ShouldReturnZero()
    {
        var properties = CreateProperties(
            new Dictionary<string, object>
            {
                ["queue"] = Encoding.UTF8.GetBytes(MainQueue),
                ["count"] = "invalid"
            });

        var result =
            TicketAssignedNotificationRetryCounter.GetRetryCount(
                properties);

        Assert.Equal(0, result);
    }

    private static BasicProperties CreateProperties(
        params Dictionary<string, object>[] deathEntries)
    {
        return new BasicProperties
        {
            Headers = new Dictionary<string, object?>
            {
                ["x-death"] = deathEntries
                    .Cast<object>()
                    .ToList()
            }
        };
    }

    private static Dictionary<string, object> CreateDeathEntry(
        string queue,
        long count)
    {
        return new Dictionary<string, object>
        {
            ["queue"] = Encoding.UTF8.GetBytes(queue),
            ["count"] = count
        };
    }
}
