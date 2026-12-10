using Microsoft.Extensions.Logging;
using NSubstitute;
using SupportPilot.Infrastructure.Redis;
using Xunit;

namespace SupportPilot.Tests.Infrastructure.Redis;

public sealed class RedisConnectionTests
{
    [Fact]
    public async Task Constructor_WhenRedisIsAvailable_ShouldCreateConnection()
    {
        var logger = Substitute.For<ILogger<RedisConnection>>();

        await using var connection = new RedisConnection(
            "localhost:6379,abortConnect=false",
            logger);

        Assert.NotNull(connection);
        Assert.NotNull(connection.Database);
    }

    [Fact]
    public async Task DisposeAsync_ShouldDisposeConnectionWithoutException()
    {
        var logger = Substitute.For<ILogger<RedisConnection>>();

        var connection = new RedisConnection(
            "localhost:6379,abortConnect=false",
            logger);

        await connection.DisposeAsync();
    }
}
