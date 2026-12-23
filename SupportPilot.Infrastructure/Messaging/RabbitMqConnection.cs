using RabbitMQ.Client;

namespace SupportPilot.Infrastructure.Messaging;

public sealed class RabbitMqConnection : IAsyncDisposable
{
    private readonly IRabbitMqConnectionFactory _connectionFactory;
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    private IConnection? _connection;
    private bool _disposed;

    public RabbitMqConnection(
        IRabbitMqConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<IChannel> CreateChannelAsync(
        CreateChannelOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        await _semaphore.WaitAsync(cancellationToken);

        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (_connection is null)
            {
                _connection =
                    await _connectionFactory.CreateConnectionAsync(
                        cancellationToken);
            }

            return await _connection.CreateChannelAsync(
                options,
                cancellationToken);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _semaphore.WaitAsync();

        try
        {
            if (_disposed)
                return;

            _disposed = true;

            if (_connection is not null)
                await _connection.DisposeAsync();
        }
        finally
        {
            _semaphore.Release();
        }
    }
}
