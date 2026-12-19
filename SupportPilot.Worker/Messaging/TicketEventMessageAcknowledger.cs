using RabbitMQ.Client;

namespace SupportPilot.Worker.Messaging;

public sealed class TicketEventMessageAcknowledger
    : ITicketEventMessageAcknowledger
{
    public ValueTask AcknowledgeAsync(
        IChannel channel,
        ulong deliveryTag,
        CancellationToken cancellationToken)
    {
        return channel.BasicAckAsync(
            deliveryTag,
            multiple: false,
            cancellationToken: cancellationToken);
    }

    public ValueTask RejectAsync(
        IChannel channel,
        ulong deliveryTag,
        bool requeue,
        CancellationToken cancellationToken)
    {
        return channel.BasicNackAsync(
            deliveryTag,
            multiple: false,
            requeue: requeue,
            cancellationToken: cancellationToken);
    }
}