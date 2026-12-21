using Microsoft.Extensions.Diagnostics.HealthChecks;
using SupportPilot.Infrastructure.Redis;

namespace SupportPilot.WebAPI.HealthChecks;

public sealed class RedisHealthCheck : IHealthCheck
{
    private readonly RedisConnection _redisConnection;

    public RedisHealthCheck(RedisConnection redisConnection)
    {
        _redisConnection = redisConnection;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var latency = await _redisConnection.Database
                .PingAsync()
                .WaitAsync(cancellationToken);

            return HealthCheckResult.Healthy(
                $"Redis is available. Response time: {latency.TotalMilliseconds:F2} ms.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return HealthCheckResult.Unhealthy(
                "Redis health check failed.",
                exception);
        }
    }
}
