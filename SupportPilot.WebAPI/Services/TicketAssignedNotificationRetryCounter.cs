using System.Collections;
using System.Text;
using RabbitMQ.Client;

namespace SupportPilot.WebAPI.Services;

public static class TicketAssignedNotificationRetryCounter
{
    private const string MainQueue =
        "supportpilot.ticket.assigned.notifications";

    public static int GetRetryCount(
        IReadOnlyBasicProperties properties)
    {
        ArgumentNullException.ThrowIfNull(properties);

        var headers = properties.Headers;

        if (headers is null ||
            !headers.TryGetValue("x-death", out var deathHeader) ||
            deathHeader is not IEnumerable deaths)
        {
            return 0;
        }

        foreach (var death in deaths)
        {
            if (death is not IDictionary deathInfo)
            {
                continue;
            }

            var queueName = GetStringValue(
                deathInfo,
                "queue");

            if (!string.Equals(
                    queueName,
                    MainQueue,
                    StringComparison.Ordinal))
            {
                continue;
            }

            var count = GetCountValue(
                deathInfo,
                "count");

            return count;
        }

        return 0;
    }

    private static string? GetStringValue(
        IDictionary dictionary,
        string key)
    {
        if (!dictionary.Contains(key))
        {
            return null;
        }

        var value = dictionary[key];

        return value switch
        {
            byte[] bytes => Encoding.UTF8.GetString(bytes),
            string text => text,
            _ => null
        };
    }

    private static int GetCountValue(
        IDictionary dictionary,
        string key)
    {
        if (!dictionary.Contains(key))
        {
            return 0;
        }

        var value = dictionary[key];

        if (value is null)
        {
            return 0;
        }

        try
        {
            return Convert.ToInt32(value);
        }
        catch (FormatException)
        {
            return 0;
        }
        catch (InvalidCastException)
        {
            return 0;
        }
        catch (OverflowException)
        {
            return 0;
        }
    }
}
