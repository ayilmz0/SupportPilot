using Microsoft.Extensions.Diagnostics.HealthChecks;
using SupportPilot.Infrastructure.Messaging;

namespace SupportPilot.WebAPI.HealthChecks;

public sealed class RabbitMqHealthCheck : IHealthCheck
{
    private readonly RabbitMqConnection _rabbitMqConnection;

    public RabbitMqHealthCheck(
        RabbitMqConnection rabbitMqConnection)
    {
        _rabbitMqConnection = rabbitMqConnection;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var channel =
                await _rabbitMqConnection.CreateChannelAsync(
                    cancellationToken: cancellationToken);

            return HealthCheckResult.Healthy(
                "RabbitMQ is available.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return HealthCheckResult.Unhealthy(
                "RabbitMQ health check failed.",
                exception);
        }
    }
}
