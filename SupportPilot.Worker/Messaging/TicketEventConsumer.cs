using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using SupportPilot.Infrastructure.Messaging;

namespace SupportPilot.Worker.Messaging;

public sealed class TicketEventConsumer : BackgroundService
{
    private const string MainExchange = "supportpilot.events";
    private const string MainQueue = "supportpilot.ticket.created.v2";
    private const string RoutingKey = "ticket.created";

    private const string RetryExchange = "supportpilot.ticket.retry.exchange";
    private const string RetryQueue = "supportpilot.ticket.retry.v2";
    private const string RetryRoutingKey = "ticket.retry";

    private const string DeadLetterExchange = "supportpilot.ticket.dlx";
    private const string DeadLetterQueue = "supportpilot.ticket.dead.v2";
    private const string DeadLetterRoutingKey = "ticket.dead";

    private const int RetryDelayMilliseconds = 10_000;

    private readonly RabbitMqConnection _connection;
    private readonly TicketEventMessageHandler _messageHandler;
    private readonly ILogger<TicketEventConsumer> _logger;

    public TicketEventConsumer(
        RabbitMqConnection connection,
        TicketEventMessageHandler messageHandler,
        ILogger<TicketEventConsumer> logger)
    {
        _connection = connection;
        _messageHandler = messageHandler;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation("Ticket event consumer starting.");

        var channelOptions = new CreateChannelOptions(
            publisherConfirmationsEnabled: true,
            publisherConfirmationTrackingEnabled: true);

        await using var channel = await _connection.CreateChannelAsync(
            channelOptions,
            stoppingToken);

        await DeclareTopologyAsync(channel, stoppingToken);

        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: 1,
            global: false,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);

        consumer.ReceivedAsync += async (_, eventArgs) =>
        {
            await _messageHandler.HandleAsync(
                channel,
                eventArgs,
                stoppingToken);
        };

        await channel.BasicConsumeAsync(
            queue: MainQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        _logger.LogInformation(
            "Ticket event consumer started. Queue: {Queue}",
            MainQueue);

        await Task.Delay(
            Timeout.Infinite,
            stoppingToken);
    }

    private async Task DeclareTopologyAsync(
        IChannel channel,
        CancellationToken cancellationToken)
    {
        // Main exchange
        await channel.ExchangeDeclareAsync(
            exchange: MainExchange,
            type: ExchangeType.Direct,
            durable: true,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        // Retry exchange
        await channel.ExchangeDeclareAsync(
            exchange: RetryExchange,
            type: ExchangeType.Direct,
            durable: true,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        // Dead-letter exchange
        await channel.ExchangeDeclareAsync(
            exchange: DeadLetterExchange,
            type: ExchangeType.Direct,
            durable: true,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        // Retry queue
        var retryQueueArguments = new Dictionary<string, object?>
        {
            ["x-message-ttl"] = RetryDelayMilliseconds,
            ["x-dead-letter-exchange"] = MainExchange,
            ["x-dead-letter-routing-key"] = RoutingKey
        };

        await channel.QueueDeclareAsync(
            queue: RetryQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: retryQueueArguments,
            cancellationToken: cancellationToken);

        await channel.QueueBindAsync(
            queue: RetryQueue,
            exchange: RetryExchange,
            routingKey: RetryRoutingKey,
            cancellationToken: cancellationToken);

        // Dead-letter queue
        await channel.QueueDeclareAsync(
            queue: DeadLetterQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        await channel.QueueBindAsync(
            queue: DeadLetterQueue,
            exchange: DeadLetterExchange,
            routingKey: DeadLetterRoutingKey,
            cancellationToken: cancellationToken);

        // Main queue
        var mainQueueArguments = new Dictionary<string, object?>
        {
            ["x-dead-letter-exchange"] = RetryExchange,
            ["x-dead-letter-routing-key"] = RetryRoutingKey
        };

        await channel.QueueDeclareAsync(
            queue: MainQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: mainQueueArguments,
            cancellationToken: cancellationToken);

        await channel.QueueBindAsync(
            queue: MainQueue,
            exchange: MainExchange,
            routingKey: RoutingKey,
            cancellationToken: cancellationToken);

        _logger.LogInformation(
            "RabbitMQ topology declared successfully.");
    }
}
