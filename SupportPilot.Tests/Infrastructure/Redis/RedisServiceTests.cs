using NSubstitute;
using SupportPilot.Infrastructure.Redis;
using Microsoft.Extensions.Logging;
using Xunit;

namespace SupportPilot.Tests.Infrastructure.Redis;

public sealed class RedisServiceTests
{
    private readonly RedisConnection _connection;
    private readonly RedisService _redisService;

    public RedisServiceTests()
    {
        var logger = Substitute.For<ILogger<RedisConnection>>();

        _connection = new RedisConnection(
            "localhost:6379,abortConnect=false",
            logger);

        _redisService = new RedisService(_connection);
    }

    private static string CreateKey()
    {
        return $"supportpilot-tests:{Guid.NewGuid()}";
    }

    [Fact]
    public async Task SetAsync_ShouldStoreValue()
    {
        var key = CreateKey();

        try
        {
            await _redisService.SetAsync(
                key,
                "test-value",
                TimeSpan.FromMinutes(1));

            var value = await _redisService.GetAsync(key);

            Assert.Equal("test-value", value);
        }
        finally
        {
            await _redisService.RemoveAsync(key);
            await _connection.DisposeAsync();
        }
    }

    [Fact]
    public async Task GetAsync_WhenKeyDoesNotExist_ShouldReturnNull()
    {
        var key = CreateKey();

        try
        {
            var result = await _redisService.GetAsync(key);

            Assert.Null(result);
        }
        finally
        {
            await _connection.DisposeAsync();
        }
    }

    [Fact]
    public async Task RemoveAsync_ShouldDeleteKey()
    {
        var key = CreateKey();

        try
        {
            await _redisService.SetAsync(
                key,
                "test-value",
                TimeSpan.FromMinutes(1));

            await _redisService.RemoveAsync(key);

            var exists = await _redisService.ExistsAsync(key);

            Assert.False(exists);
        }
        finally
        {
            await _redisService.RemoveAsync(key);
            await _connection.DisposeAsync();
        }
    }

    [Fact]
    public async Task ExistsAsync_WhenKeyExists_ShouldReturnTrue()
    {
        var key = CreateKey();

        try
        {
            await _redisService.SetAsync(
                key,
                "test-value",
                TimeSpan.FromMinutes(1));

            var exists = await _redisService.ExistsAsync(key);

            Assert.True(exists);
        }
        finally
        {
            await _redisService.RemoveAsync(key);
            await _connection.DisposeAsync();
        }
    }

    [Fact]
    public async Task ExistsAsync_WhenKeyDoesNotExist_ShouldReturnFalse()
    {
        var key = CreateKey();

        try
        {
            var exists = await _redisService.ExistsAsync(key);

            Assert.False(exists);
        }
        finally
        {
            await _connection.DisposeAsync();
        }
    }

    [Fact]
    public async Task SetAsync_WhenCancellationRequested_ShouldThrow()
    {
        using var cancellationTokenSource = new CancellationTokenSource();
        cancellationTokenSource.Cancel();

        var key = CreateKey();

        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => _redisService.SetAsync(
                    key,
                    "test-value",
                    TimeSpan.FromMinutes(1),
                    cancellationTokenSource.Token));

            Assert.False(await _redisService.ExistsAsync(key));
        }
        finally
        {
            await _connection.DisposeAsync();
        }
    }

    [Fact]
    public async Task GetAsync_WhenCancellationRequested_ShouldThrow()
    {
        using var cancellationTokenSource = new CancellationTokenSource();
        cancellationTokenSource.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _redisService.GetAsync(
                CreateKey(),
                cancellationTokenSource.Token));

        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task RemoveAsync_WhenCancellationRequested_ShouldThrow()
    {
        using var cancellationTokenSource = new CancellationTokenSource();
        cancellationTokenSource.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _redisService.RemoveAsync(
                CreateKey(),
                cancellationTokenSource.Token));

        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task ExistsAsync_WhenCancellationRequested_ShouldThrow()
    {
        using var cancellationTokenSource = new CancellationTokenSource();
        cancellationTokenSource.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _redisService.ExistsAsync(
                CreateKey(),
                cancellationTokenSource.Token));

        await _connection.DisposeAsync();
    }
}
