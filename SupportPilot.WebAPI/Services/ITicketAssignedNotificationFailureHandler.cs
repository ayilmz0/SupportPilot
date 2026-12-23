using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace SupportPilot.WebAPI.Services;

public interface ITicketAssignedNotificationFailureHandler
{
    Task HandleAsync(
        IChannel channel,
        BasicDeliverEventArgs eventArgs,
        Exception exception,
        CancellationToken cancellationToken = default);
}