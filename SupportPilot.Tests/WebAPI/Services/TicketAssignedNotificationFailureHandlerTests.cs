using Microsoft.Extensions.Logging;
using NSubstitute;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using SupportPilot.WebAPI.Services;
using Xunit;

namespace SupportPilot.Tests.WebAPI.Services;

public sealed class TicketAssignedNotificationFailureHandlerTests
{
    private readonly IChannel _channel;
    private readonly ILogger<TicketAssignedNotificationFailureHandler> _logger;
    private readonly TicketAssignedNotificationFailureHandler _handler;

    public TicketAssignedNotificationFailureHandlerTests()
    {
        _channel = Substitute.For<IChannel>();

        _logger =
            Substitute.For<ILogger<TicketAssignedNotificationFailureHandler>>();

        _handler = new TicketAssignedNotificationFailureHandler(_logger);
    }

    [Fact]
    public async Task HandleAsync_WhenRetryCountIsZero_ShouldNackWithoutRequeue()
    {
        var eventArgs = CreateEventArgs(
            CreatePropertiesWithRetryCount(0));

        await _handler.HandleAsync(
            _channel,
            eventArgs,
            new Exception("Notification failed"));

        await _channel.Received(1).BasicNackAsync(
            eventArgs.DeliveryTag,
            multiple: false,
            requeue: false,
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenRetryCountIsTwo_ShouldNackWithoutRequeue()
    {
        var eventArgs = CreateEventArgs(
            CreatePropertiesWithRetryCount(2));

        await _handler.HandleAsync(
            _channel,
            eventArgs,
            new Exception("Notification failed"));

        await _channel.Received(1).BasicNackAsync(
            eventArgs.DeliveryTag,
            multiple: false,
            requeue: false,
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenRetryCountIsThree_ShouldPublishToDlqAndAck()
    {
        var eventArgs = CreateEventArgs(
            CreatePropertiesWithRetryCount(3));

        await _handler.HandleAsync(
            _channel,
            eventArgs,
            new Exception("Notification failed"));

        await _channel.Received(1).BasicPublishAsync(
            exchange: "supportpilot.ticket.assigned.dlx",
            routingKey: "ticket.assigned.dead",
            mandatory: true,
            basicProperties: Arg.Any<BasicProperties>(),
            body: Arg.Any<ReadOnlyMemory<byte>>(),
            cancellationToken: Arg.Any<CancellationToken>());

        await _channel.Received(1).BasicAckAsync(
            eventArgs.DeliveryTag,
            multiple: false,
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenDlqPublishFails_ShouldNotAck()
    {
        var eventArgs = CreateEventArgs(
            CreatePropertiesWithRetryCount(3));

        _channel.BasicPublishAsync(
        exchange: "supportpilot.ticket.assigned.dlx",
        routingKey: "ticket.assigned.dead",
        mandatory: true,
        basicProperties: Arg.Any<BasicProperties>(),
        body: Arg.Any<ReadOnlyMemory<byte>>(),
        cancellationToken: Arg.Any<CancellationToken>())
    .Returns<ValueTask>(
        _ => ValueTask.FromException(
            new InvalidOperationException("RabbitMQ unavailable")));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _handler.HandleAsync(
                _channel,
                eventArgs,
                new Exception("Notification failed")));

        await _channel.DidNotReceive().BasicAckAsync(
            Arg.Any<ulong>(),
            Arg.Any<bool>(),
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenCancellationRequested_ShouldThrow()
    {
        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        var eventArgs = CreateEventArgs(
            CreatePropertiesWithRetryCount(0));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _handler.HandleAsync(
                _channel,
                eventArgs,
                new Exception("Notification failed"),
                cancellationTokenSource.Token));

        await _channel.DidNotReceive().BasicNackAsync(
            Arg.Any<ulong>(),
            Arg.Any<bool>(),
            Arg.Any<bool>(),
            cancellationToken: Arg.Any<CancellationToken>());
    }

    private static BasicDeliverEventArgs CreateEventArgs(
        IReadOnlyBasicProperties properties)
    {
        return new BasicDeliverEventArgs(
            consumerTag: "test-consumer",
            deliveryTag: 1,
            redelivered: false,
            exchange: "supportpilot.events",
            routingKey: "ticket.assigned",
            properties: properties,
            body: new ReadOnlyMemory<byte>([1, 2, 3]));
    }

    private static BasicProperties CreatePropertiesWithRetryCount(int retryCount)
    {
        return new BasicProperties
        {
            MessageId = "test-message",
            Headers = new Dictionary<string, object?>
            {
                ["x-death"] = new List<object>
                {
                    new Dictionary<string, object>
                    {
                        ["queue"] = "supportpilot.ticket.assigned.notifications",
                        ["count"] = (long)retryCount
                    }
                }
            }
        };
    }
}