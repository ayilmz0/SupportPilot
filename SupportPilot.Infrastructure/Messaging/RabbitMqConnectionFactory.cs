using RabbitMQ.Client;

namespace SupportPilot.Infrastructure.Messaging;

public sealed class RabbitMqConnectionFactory : IRabbitMqConnectionFactory
{
    private readonly ConnectionFactory _factory;

    public RabbitMqConnectionFactory(RabbitMqSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        _factory = new ConnectionFactory
        {
            HostName = settings.Host,
            Port = settings.Port,
            VirtualHost = settings.VirtualHost,
            UserName = settings.UserName,
            Password = settings.Password,
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
        };
    }

    public Task<IConnection> CreateConnectionAsync(
        CancellationToken cancellationToken = default)
    {
        return _factory.CreateConnectionAsync(cancellationToken);
    }
}