using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using SupportPilot.Application.Common.Interfaces;
using Xunit;

namespace SupportPilot.Tests.Worker;

public sealed class WorkerTests
{
    [Fact]
    public async Task ExecuteAsync_ShouldRunCleanupImmediately()
    {
        var repository = Substitute.For<IRevokedAccessTokenRepository>();

        var cleanupCalled = new TaskCompletionSource<DateTime>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        repository
            .DeleteExpiredAsync(
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var utcNow = callInfo.ArgAt<DateTime>(0);

                cleanupCalled.TrySetResult(utcNow);

                return Task.FromResult(3);
            });

        var services = new ServiceCollection();

        services.AddScoped<IRevokedAccessTokenRepository>(
            _ => repository);

        using var serviceProvider = services.BuildServiceProvider();

        var logger = Substitute.For<ILogger<SupportPilot.Worker.Worker>>();

        var worker = new SupportPilot.Worker.Worker(
            serviceProvider.GetRequiredService<IServiceScopeFactory>(),
            logger);

        await worker.StartAsync(CancellationToken.None);

        try
        {
            var utcNow = await cleanupCalled.Task.WaitAsync(
                TimeSpan.FromSeconds(5));

            Assert.Equal(DateTimeKind.Utc, utcNow.Kind);

            await repository.Received(1).DeleteExpiredAsync(
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>());
        }
        finally
        {
            using var timeout = new CancellationTokenSource(
                TimeSpan.FromSeconds(5));

            await worker.StopAsync(timeout.Token);
            worker.Dispose();
        }
    }

    [Fact]
    public async Task ExecuteAsync_WhenRepositoryThrows_ShouldContinueRunning()
    {
        var repository = Substitute.For<IRevokedAccessTokenRepository>();

        var cleanupCalled = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        repository
            .DeleteExpiredAsync(
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                cleanupCalled.TrySetResult();

                return Task.FromException<int>(
                    new InvalidOperationException("Database error."));
            });

        var services = new ServiceCollection();

        services.AddScoped<IRevokedAccessTokenRepository>(
            _ => repository);

        using var serviceProvider = services.BuildServiceProvider();

        var logger = Substitute.For<ILogger<SupportPilot.Worker.Worker>>();

        var worker = new SupportPilot.Worker.Worker(
            serviceProvider.GetRequiredService<IServiceScopeFactory>(),
            logger);

        await worker.StartAsync(CancellationToken.None);

        try
        {
            await cleanupCalled.Task.WaitAsync(
                TimeSpan.FromSeconds(5));

            Assert.NotNull(worker.ExecuteTask);
            Assert.False(worker.ExecuteTask.IsCompleted);
        }
        finally
        {
            using var timeout = new CancellationTokenSource(
                TimeSpan.FromSeconds(5));

            await worker.StopAsync(timeout.Token);
            worker.Dispose();
        }
    }

    [Fact]
    public async Task StopAsync_ShouldStopWorker()
    {
        var repository = Substitute.For<IRevokedAccessTokenRepository>();

        var cleanupCalled = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        repository
            .DeleteExpiredAsync(
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                cleanupCalled.TrySetResult();

                return Task.FromResult(0);
            });

        var services = new ServiceCollection();

        services.AddScoped<IRevokedAccessTokenRepository>(
            _ => repository);

        using var serviceProvider = services.BuildServiceProvider();

        var logger = Substitute.For<ILogger<SupportPilot.Worker.Worker>>();

        var worker = new SupportPilot.Worker.Worker(
            serviceProvider.GetRequiredService<IServiceScopeFactory>(),
            logger);

        await worker.StartAsync(CancellationToken.None);

        await cleanupCalled.Task.WaitAsync(
            TimeSpan.FromSeconds(5));

        using var timeout = new CancellationTokenSource(
            TimeSpan.FromSeconds(5));

        await worker.StopAsync(timeout.Token);

        Assert.True(worker.ExecuteTask!.IsCompleted);
        Assert.True(worker.ExecuteTask.IsCanceled);

        worker.Dispose();
    }
}
