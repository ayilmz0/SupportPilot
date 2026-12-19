using System.Text;
using RabbitMQ.Client;

namespace SupportPilot.Worker.Messaging;

public static class TicketEventRetryCounter
{
    private const string MainQueue =
        "supportpilot.ticket.created.v2";

    public static int GetRetryCount(
        IReadOnlyBasicProperties properties)
    {
        if (properties.Headers is null ||
            !properties.Headers.TryGetValue(
                "x-death",
                out var deathHeader) ||
            deathHeader is not IList<object> deaths)
        {
            return 0;
        }

        foreach (var death in deaths)
        {
            if (death is not IDictionary<string, object> deathEntry)
                continue;

            if (!deathEntry.TryGetValue(
                    "queue",
                    out var queueValue) ||
                queueValue is not byte[] queueBytes)
            {
                continue;
            }

            var queueName = Encoding.UTF8.GetString(queueBytes);

            if (queueName == MainQueue &&
                deathEntry.TryGetValue("count", out var countValue))
            {
                return Convert.ToInt32(countValue);
            }
        }

        return 0;
    }
}
