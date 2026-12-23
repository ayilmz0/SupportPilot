using NSubstitute;
using RabbitMQ.Client;
using SupportPilot.Infrastructure.Messaging;
using Xunit;

namespace SupportPilot.Tests.Infrastructure.Messaging;

public sealed class RabbitMqConnectionTests
{
    private readonly IRabbitMqConnectionFactory _factory;
    private readonly IConnection _connection;
    private readonly IChannel _channel;
    private readonly RabbitMqConnection _rabbitMqConnection;

    public RabbitMqConnectionTests()
    {
        _factory = Substitute.For<IRabbitMqConnectionFactory>();
        _connection = Substitute.For<IConnection>();
        _channel = Substitute.For<IChannel>();

        _factory.CreateConnectionAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(_connection));

        _connection.CreateChannelAsync(
        Arg.Any<CreateChannelOptions?>(),
        Arg.Any<CancellationToken>())
    .Returns(Task.FromResult(_channel));

        _rabbitMqConnection = new RabbitMqConnection(_factory);
    }

    [Fact]
    public async Task CreateChannelAsync_ShouldCreateConnectionAndChannel()
    {
        var result = await _rabbitMqConnection.CreateChannelAsync();

        Assert.Same(_channel, result);

        await _factory.Received(1).CreateConnectionAsync(
            Arg.Any<CancellationToken>());

        await _connection.Received(1).CreateChannelAsync(
            Arg.Any<CreateChannelOptions?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateChannelAsync_ShouldReuseExistingConnection()
    {
        await _rabbitMqConnection.CreateChannelAsync();
        await _rabbitMqConnection.CreateChannelAsync();

        await _factory.Received(1).CreateConnectionAsync(
            Arg.Any<CancellationToken>());

        await _connection.Received(2).CreateChannelAsync(
            Arg.Any<CreateChannelOptions?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DisposeAsync_WhenConnectionExists_ShouldDisposeConnection()
    {
        await _rabbitMqConnection.CreateChannelAsync();

        await _rabbitMqConnection.DisposeAsync();

        await _connection.Received(1).DisposeAsync();
    }

    [Fact]
    public async Task DisposeAsync_WhenConnectionDoesNotExist_ShouldNotCreateConnection()
    {
        await _rabbitMqConnection.DisposeAsync();

        await _factory.DidNotReceive().CreateConnectionAsync(
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateChannelAsync_AfterDispose_ShouldThrowObjectDisposedException()
    {
        await _rabbitMqConnection.DisposeAsync();

        await Assert.ThrowsAsync<ObjectDisposedException>(
            () => _rabbitMqConnection.CreateChannelAsync());
    }

    [Fact]
    public async Task DisposeAsync_CalledMultipleTimes_ShouldDisposeConnectionOnlyOnce()
    {
        await _rabbitMqConnection.CreateChannelAsync();

        await _rabbitMqConnection.DisposeAsync();
        await _rabbitMqConnection.DisposeAsync();

        await _connection.Received(1).DisposeAsync();
    }

    [Fact]
    public async Task CreateChannelAsync_WhenFactoryThrows_ShouldAllowRetry()
    {
        _factory.CreateConnectionAsync(Arg.Any<CancellationToken>())
            .Returns(
                Task.FromException<IConnection>(
                    new InvalidOperationException("Connection failed")),
                Task.FromResult(_connection));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _rabbitMqConnection.CreateChannelAsync());

        var result = await _rabbitMqConnection.CreateChannelAsync();

        Assert.Same(_channel, result);

        await _factory.Received(2).CreateConnectionAsync(
            Arg.Any<CancellationToken>());
    }
}
