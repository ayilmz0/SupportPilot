using RabbitMQ.Client;

namespace SupportPilot.Worker.Messaging;

public interface ITicketEventMessageAcknowledger
{
    ValueTask AcknowledgeAsync(
        IChannel channel,
        ulong deliveryTag,
        CancellationToken cancellationToken);

    ValueTask RejectAsync(
        IChannel channel,
        ulong deliveryTag,
        bool requeue,
        CancellationToken cancellationToken);
}