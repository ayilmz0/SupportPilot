using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using SupportPilot.Infrastructure.Messaging;

namespace SupportPilot.WebAPI.Services;

public sealed class TicketAssignedNotificationConsumer : BackgroundService
{
    private const string MainExchange = "supportpilot.events";
    private const string MainQueue = "supportpilot.ticket.assigned.notifications";
    private const string RoutingKey = "ticket.assigned";

    private const string RetryExchange = "supportpilot.ticket.assigned.retry.exchange";
    private const string RetryQueue = "supportpilot.ticket.assigned.retry";
    private const string RetryRoutingKey = "ticket.assigned.retry";

    private const string DeadLetterExchange = "supportpilot.ticket.assigned.dlx";
    private const string DeadLetterQueue = "supportpilot.ticket.assigned.dead";
    private const string DeadLetterRoutingKey = "ticket.assigned.dead";

    private const int RetryDelayMilliseconds = 10_000;

    private readonly RabbitMqConnection _connection;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<TicketAssignedNotificationConsumer> _logger;
    private readonly ITicketAssignedNotificationFailureHandler _failureHandler;

    public TicketAssignedNotificationConsumer(
        RabbitMqConnection connection,
        IServiceScopeFactory scopeFactory,
        ILogger<TicketAssignedNotificationConsumer> logger,
        ITicketAssignedNotificationFailureHandler failureHandler)
    {
        _connection = connection;
        _scopeFactory = scopeFactory;
        _logger = logger;
        _failureHandler = failureHandler;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Ticket assigned notification consumer starting.");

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
            await HandleMessageAsync(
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
            "Ticket assigned notification consumer started. Queue: {Queue}",
            MainQueue);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    private async Task DeclareTopologyAsync(
        IChannel channel,
        CancellationToken cancellationToken)
    {
        await channel.ExchangeDeclareAsync(
            MainExchange,
            ExchangeType.Direct,
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken);

        await channel.ExchangeDeclareAsync(
            RetryExchange,
            ExchangeType.Direct,
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken);

        await channel.ExchangeDeclareAsync(
            DeadLetterExchange,
            ExchangeType.Direct,
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken);

        var retryArguments = new Dictionary<string, object?>
        {
            ["x-message-ttl"] = RetryDelayMilliseconds,
            ["x-dead-letter-exchange"] = MainExchange,
            ["x-dead-letter-routing-key"] = RoutingKey
        };

        await channel.QueueDeclareAsync(
            RetryQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: retryArguments,
            cancellationToken: cancellationToken);

        await channel.QueueBindAsync(
            RetryQueue,
            RetryExchange,
            RetryRoutingKey,
            cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            DeadLetterQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        await channel.QueueBindAsync(
            DeadLetterQueue,
            DeadLetterExchange,
            DeadLetterRoutingKey,
            cancellationToken: cancellationToken);

        var mainArguments = new Dictionary<string, object?>
        {
            ["x-dead-letter-exchange"] = RetryExchange,
            ["x-dead-letter-routing-key"] = RetryRoutingKey
        };

        await channel.QueueDeclareAsync(
            MainQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: mainArguments,
            cancellationToken: cancellationToken);

        await channel.QueueBindAsync(
            MainQueue,
            MainExchange,
            RoutingKey,
            cancellationToken: cancellationToken);

        _logger.LogInformation(
            "Ticket assigned notification RabbitMQ topology declared.");
    }

    private async Task HandleMessageAsync(
        IChannel channel,
        BasicDeliverEventArgs eventArgs,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            using var scope = _scopeFactory.CreateScope();

            var handler = scope.ServiceProvider
                .GetRequiredService<TicketAssignedNotificationHandler>();

            await handler.HandleAsync(
                eventArgs.Body,
                cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            await HandleFailureAsync(
                channel,
                eventArgs,
                exception,
                cancellationToken);

            return;
        }

        await channel.BasicAckAsync(
            eventArgs.DeliveryTag,
            multiple: false,
            cancellationToken: cancellationToken);

        _logger.LogInformation(
            "Assignment notification message acknowledged. DeliveryTag: {DeliveryTag}",
            eventArgs.DeliveryTag);
    }

    private Task HandleFailureAsync(
        IChannel channel,
        BasicDeliverEventArgs eventArgs,
        Exception exception,
        CancellationToken cancellationToken)
    {
        return _failureHandler.HandleAsync(
            channel,
            eventArgs,
            exception,
            cancellationToken);
    }
}
