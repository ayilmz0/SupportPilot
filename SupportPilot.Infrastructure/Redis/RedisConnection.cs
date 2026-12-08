using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace SupportPilot.Infrastructure.Redis;

public sealed class RedisConnection : IAsyncDisposable
{
    private readonly ConnectionMultiplexer _connection;

    public RedisConnection(
        string connectionString,
        ILogger<RedisConnection> logger)
    {
        var options = ConfigurationOptions.Parse(connectionString);

        // İlk bağlantı başarısız olsa bile yeniden bağlanmayı dene.
        options.AbortOnConnectFail = false;

        // Bağlantı ayarları.
        options.ConnectRetry = 3;
        options.ConnectTimeout = 5000;
        options.SyncTimeout = 5000;
        options.KeepAlive = 60;

        // Yeniden bağlantı denemeleri arasında artan bekleme.
        options.ReconnectRetryPolicy = new ExponentialRetry(5000);

        _connection = ConnectionMultiplexer.Connect(options);

        // Bağlantı olaylarını logla.
        _connection.ConnectionFailed += (_, args) =>
        {
            logger.LogWarning(
                args.Exception,
                "Redis connection failed. Endpoint: {EndPoint}",
                args.EndPoint);
        };

        _connection.ConnectionRestored += (_, args) =>
        {
            logger.LogInformation(
                "Redis connection restored. Endpoint: {EndPoint}",
                args.EndPoint);
        };
    }

    public IDatabase Database => _connection.GetDatabase();

    public async ValueTask DisposeAsync()
    {
        await _connection.DisposeAsync();
    }
}
