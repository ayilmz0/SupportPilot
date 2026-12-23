using RabbitMQ.Client;

namespace SupportPilot.Infrastructure.Messaging;

public interface IRabbitMqConnectionFactory
{
    Task<IConnection> CreateConnectionAsync(
        CancellationToken cancellationToken = default);
}