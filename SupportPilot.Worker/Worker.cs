using SupportPilot.Application.Common.Interfaces;

namespace SupportPilot.Worker;

public sealed class Worker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<Worker> _logger;

    public Worker(
        IServiceScopeFactory scopeFactory,
        ILogger<Worker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Revoked access token cleanup worker started.");

        using var timer = new PeriodicTimer(
            TimeSpan.FromHours(1));

        do
        {
            try
            {
                await using var scope =
                    _scopeFactory.CreateAsyncScope();

                var repository = scope.ServiceProvider
                    .GetRequiredService<IRevokedAccessTokenRepository>();

                var deletedCount =
                    await repository.DeleteExpiredAsync(
                        DateTime.UtcNow,
                        stoppingToken);

                _logger.LogInformation(
                    "Expired access token cleanup completed. Deleted records: {DeletedCount}",
                    deletedCount);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Expired access token cleanup failed.");
            }
        }
        while (
            !stoppingToken.IsCancellationRequested &&
            await timer.WaitForNextTickAsync(stoppingToken));
    }
}
