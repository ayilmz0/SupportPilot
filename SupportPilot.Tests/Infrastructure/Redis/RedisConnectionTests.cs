using Microsoft.Extensions.Logging;
using NSubstitute;
using SupportPilot.Infrastructure.Redis;
using Xunit;

namespace SupportPilot.Tests.Infrastructure.Redis;

public sealed class RedisConnectionTests
{
    private const string ConnectionString =
        "localhost:6379,abortConnect=false";

    private static ILogger<RedisConnection> CreateLogger()
    {
        return Substitute.For<ILogger<RedisConnection>>();
    }

    [Fact]
    public async Task Constructor_WhenRedisIsAvailable_ShouldCreateConnection()
    {
        await using var connection = new RedisConnection(
            ConnectionString,
            CreateLogger());

        Assert.NotNull(connection);
        Assert.NotNull(connection.Database);
    }

    [Fact]
    public async Task Database_ShouldReturnDatabaseInstance()
    {
        await using var connection = new RedisConnection(
            ConnectionString,
            CreateLogger());

        var database = connection.Database;

        Assert.NotNull(database);
        Assert.Same(database, connection.Database);
    }

    [Fact]
    public async Task Constructor_WithDifferentDatabase_ShouldCreateConnection()
    {
        await using var connection = new RedisConnection(
            "localhost:6379,defaultDatabase=1,abortConnect=false",
            CreateLogger());

        Assert.NotNull(connection.Database);
        Assert.Equal(1, connection.Database.Database);
    }

    [Fact]
    public async Task DisposeAsync_ShouldDisposeConnectionWithoutException()
    {
        var connection = new RedisConnection(
            ConnectionString,
            CreateLogger());

        await connection.DisposeAsync();
    }

    [Fact]
    public async Task DisposeAsync_CalledMultipleTimes_ShouldNotThrow()
    {
        var connection = new RedisConnection(
            ConnectionString,
            CreateLogger());

        await connection.DisposeAsync();

        await connection.DisposeAsync();
    }
}
