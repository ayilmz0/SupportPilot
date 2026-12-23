using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using SupportPilot.Application.Events.Tickets;
using SupportPilot.Infrastructure.Messaging;
using SupportPilot.WebAPI.Services;
using Xunit;

namespace SupportPilot.Tests.WebAPI.Services;

public sealed class TicketAssignedNotificationConsumerTests
{
    private readonly IRabbitMqConnectionFactory _factory;
    private readonly IConnection _rabbitConnection;
    private readonly IChannel _channel;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IServiceScope _scope;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<TicketAssignedNotificationConsumer> _logger;
    private readonly ITicketAssignedNotificationFailureHandler _failureHandler;
    private readonly IRealtimeNotificationService _notificationService;
    private readonly TicketAssignedNotificationHandler _notificationHandler;
    private readonly RabbitMqConnection _connection;

    private IAsyncBasicConsumer? _registeredConsumer;

    public TicketAssignedNotificationConsumerTests()
    {
        _factory = Substitute.For<IRabbitMqConnectionFactory>();
        _rabbitConnection = Substitute.For<IConnection>();
        _channel = Substitute.For<IChannel>();
        _scopeFactory = Substitute.For<IServiceScopeFactory>();
        _scope = Substitute.For<IServiceScope>();
        _serviceProvider = Substitute.For<IServiceProvider>();

        _logger = Substitute.For<ILogger<TicketAssignedNotificationConsumer>>();
        _failureHandler = Substitute.For<ITicketAssignedNotificationFailureHandler>();
        _notificationService = Substitute.For<IRealtimeNotificationService>();

        _notificationHandler = new TicketAssignedNotificationHandler(
            _notificationService,
            Substitute.For<ILogger<TicketAssignedNotificationHandler>>());

        _factory.CreateConnectionAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(_rabbitConnection));

        _rabbitConnection.CreateChannelAsync(
                Arg.Any<CreateChannelOptions?>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(_channel));

        _connection = new RabbitMqConnection(_factory);

        _scopeFactory.CreateScope().Returns(_scope);
        _scope.ServiceProvider.Returns(_serviceProvider);

        _serviceProvider
            .GetService(typeof(TicketAssignedNotificationHandler))
            .Returns(_notificationHandler);

        _channel.BasicConsumeAsync(
                Arg.Any<string>(),
                Arg.Any<bool>(),
                Arg.Any<string>(),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Any<IDictionary<string, object?>?>(),
                Arg.Any<IAsyncBasicConsumer>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                _registeredConsumer =
                    callInfo.Arg<IAsyncBasicConsumer>();

                return Task.FromResult("consumer-tag");
            });
    }

    [Fact]
    public async Task StartAsync_ShouldCreateRabbitMqChannel()
    {
        var consumer = CreateConsumer();

        await consumer.StartAsync(CancellationToken.None);
        await WaitForStartupAsync();

        await _factory.Received(1).CreateConnectionAsync(
            Arg.Any<CancellationToken>());

        await _rabbitConnection.Received(1).CreateChannelAsync(
            Arg.Any<CreateChannelOptions?>(),
            Arg.Any<CancellationToken>());

        await consumer.StopAsync(CancellationToken.None);
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task StartAsync_ShouldDeclareRabbitMqTopology()
    {
        var consumer = CreateConsumer();

        await consumer.StartAsync(CancellationToken.None);
        await WaitForStartupAsync();

        await _channel.Received(1).ExchangeDeclareAsync(
            "supportpilot.events",
            ExchangeType.Direct,
            true,
            false,
            cancellationToken: Arg.Any<CancellationToken>());

        await _channel.Received(1).ExchangeDeclareAsync(
            "supportpilot.ticket.assigned.retry.exchange",
            ExchangeType.Direct,
            true,
            false,
            cancellationToken: Arg.Any<CancellationToken>());

        await _channel.Received(1).ExchangeDeclareAsync(
            "supportpilot.ticket.assigned.dlx",
            ExchangeType.Direct,
            true,
            false,
            cancellationToken: Arg.Any<CancellationToken>());

        await _channel.Received(1).QueueBindAsync(
            "supportpilot.ticket.assigned.notifications",
            "supportpilot.events",
            "ticket.assigned",
            cancellationToken: Arg.Any<CancellationToken>());

        await _channel.Received(1).QueueBindAsync(
            "supportpilot.ticket.assigned.retry",
            "supportpilot.ticket.assigned.retry.exchange",
            "ticket.assigned.retry",
            cancellationToken: Arg.Any<CancellationToken>());

        await _channel.Received(1).QueueBindAsync(
            "supportpilot.ticket.assigned.dead",
            "supportpilot.ticket.assigned.dlx",
            "ticket.assigned.dead",
            cancellationToken: Arg.Any<CancellationToken>());

        await consumer.StopAsync(CancellationToken.None);
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task StartAsync_ShouldConfigurePrefetchCountAsOne()
    {
        var consumer = CreateConsumer();

        await consumer.StartAsync(CancellationToken.None);
        await WaitForStartupAsync();

        await _channel.Received(1).BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: 1,
            global: false,
            cancellationToken: Arg.Any<CancellationToken>());

        await consumer.StopAsync(CancellationToken.None);
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task StartAsync_ShouldConsumeMainQueueWithManualAcknowledgement()
    {
        var consumer = CreateConsumer();

        await consumer.StartAsync(CancellationToken.None);
        await WaitForStartupAsync();

        await _channel.Received(1).BasicConsumeAsync(
            queue: "supportpilot.ticket.assigned.notifications",
            autoAck: false,
            consumer: Arg.Any<IAsyncBasicConsumer>(),
            cancellationToken: Arg.Any<CancellationToken>());

        await consumer.StopAsync(CancellationToken.None);
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task ReceivedAsync_WhenMessageIsValid_ShouldSendNotificationAndAcknowledge()
    {
        var consumer = CreateConsumer();

        await consumer.StartAsync(CancellationToken.None);
        await WaitForStartupAsync();

        Assert.NotNull(_registeredConsumer);

        var assignedEvent = CreateAssignedEvent();
        var body = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(
            assignedEvent);

        await DeliverMessageAsync(1, body);

        await _notificationService.Received(1).SendToUserAsync(
            assignedEvent.AgentId.ToString(),
            "New Ticket Assigned",
            Arg.Is<string>(message => message.Contains("Test ticket")),
            Arg.Any<CancellationToken>());

        await _channel.Received(1).BasicAckAsync(
            1,
            multiple: false,
            cancellationToken: Arg.Any<CancellationToken>());

        await consumer.StopAsync(CancellationToken.None);
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task ReceivedAsync_WhenHandlerThrows_ShouldInvokeFailureHandler()
    {
        var consumer = CreateConsumer();

        await consumer.StartAsync(CancellationToken.None);
        await WaitForStartupAsync();

        Assert.NotNull(_registeredConsumer);

        _serviceProvider
            .GetService(typeof(TicketAssignedNotificationHandler))
            .Returns(_ =>
            {
                throw new InvalidOperationException("Handler failed");
            });

        var body = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(
            CreateAssignedEvent());

        await DeliverMessageAsync(2, body);

        await _failureHandler.Received(1).HandleAsync(
            _channel,
            Arg.Is<BasicDeliverEventArgs>(
                args => args.DeliveryTag == 2),
            Arg.Is<Exception>(
                exception => exception.Message == "Handler failed"),
            Arg.Any<CancellationToken>());

        await _channel.DidNotReceive().BasicAckAsync(
            2,
            multiple: false,
            cancellationToken: Arg.Any<CancellationToken>());

        await consumer.StopAsync(CancellationToken.None);
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task ReceivedAsync_WhenCancellationTokenIsCancelled_ShouldNotAcknowledgeOrRejectMessage()
    {
        var consumer = CreateConsumer();

        using var cancellationTokenSource = new CancellationTokenSource();

        await consumer.StartAsync(cancellationTokenSource.Token);
        await WaitForStartupAsync();

        Assert.NotNull(_registeredConsumer);

        cancellationTokenSource.Cancel();

        await DeliverMessageAsync(
            3,
            System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(
                CreateAssignedEvent()));

        await _channel.DidNotReceive().BasicAckAsync(
            3,
            multiple: false,
            cancellationToken: Arg.Any<CancellationToken>());

        await _failureHandler.DidNotReceive().HandleAsync(
            Arg.Any<IChannel>(),
            Arg.Any<BasicDeliverEventArgs>(),
            Arg.Any<Exception>(),
            Arg.Any<CancellationToken>());

        await consumer.StopAsync(CancellationToken.None);
        await _connection.DisposeAsync();
    }

    private async Task DeliverMessageAsync(
        ulong deliveryTag,
        ReadOnlyMemory<byte> body)
    {
        await ((AsyncEventingBasicConsumer)_registeredConsumer!)
            .HandleBasicDeliverAsync(
                "consumer-tag",
                deliveryTag,
                false,
                "supportpilot.events",
                "ticket.assigned",
                new BasicProperties(),
                body,
                CancellationToken.None);
    }

    private static TicketAssignedEvent CreateAssignedEvent()
    {
        return new TicketAssignedEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Test ticket",
            DateTime.UtcNow);
    }

    private static async Task WaitForStartupAsync()
    {
        await Task.Delay(200);
    }

    private TicketAssignedNotificationConsumer CreateConsumer()
    {
        return new TicketAssignedNotificationConsumer(
            _connection,
            _scopeFactory,
            _logger,
            _failureHandler);
    }
}
