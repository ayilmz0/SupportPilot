using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Application.Events.Tickets;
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

    private const string ProcessedKeyPrefix =
        "supportpilot:processed:ticket-created:";

    private const int MaxRetries = 3;
    private const int RetryDelayMilliseconds = 10_000;

    private static readonly TimeSpan ProcessingExpiration =
        TimeSpan.FromMinutes(5);

    private static readonly TimeSpan ProcessedExpiration =
        TimeSpan.FromDays(7);

    private readonly RabbitMqConnection _connection;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<TicketEventConsumer> _logger;

    public TicketEventConsumer(
        RabbitMqConnection connection,
        IServiceScopeFactory scopeFactory,
        ILogger<TicketEventConsumer> logger)
    {
        _connection = connection;
        _scopeFactory = scopeFactory;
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
            // Her mesaj için ayrı DI scope.
            using var scope = _scopeFactory.CreateScope();

            var redisService = scope.ServiceProvider
                .GetRequiredService<IRedisService>();

            string? idempotencyKey = null;
            var processingLockAcquired = false;
            var processingCompleted = false;

            try
            {
                var ticketEvent =
                    JsonSerializer.Deserialize<TicketCreatedEvent>(
                        eventArgs.Body.ToArray());

                if (ticketEvent is null)
                {
                    throw new JsonException(
                        "TicketCreatedEvent could not be deserialized.");
                }

                idempotencyKey =
                    $"{ProcessedKeyPrefix}{ticketEvent.TicketId}";

                // Daha önce başarıyla işlenmiş mi?
                var existingStatus = await redisService.GetAsync(
                    idempotencyKey,
                    stoppingToken);

                if (existingStatus == "completed")
                {
                    _logger.LogInformation(
                        "Duplicate ticket event detected. TicketId: {TicketId}",
                        ticketEvent.TicketId);

                    await channel.BasicAckAsync(
                        eventArgs.DeliveryTag,
                        multiple: false,
                        cancellationToken: stoppingToken);

                    return;
                }

                // Atomik olarak processing kaydı oluştur.
                processingLockAcquired =
                    await redisService.SetIfNotExistsAsync(
                        idempotencyKey,
                        "processing",
                        ProcessingExpiration,
                        stoppingToken);

                if (!processingLockAcquired)
                {
                    existingStatus = await redisService.GetAsync(
                        idempotencyKey,
                        stoppingToken);

                    if (existingStatus == "completed")
                    {
                        _logger.LogInformation(
                            "Duplicate ticket event detected. TicketId: {TicketId}",
                            ticketEvent.TicketId);

                        await channel.BasicAckAsync(
                            eventArgs.DeliveryTag,
                            multiple: false,
                            cancellationToken: stoppingToken);

                        return;
                    }

                    // Başka bir işlem halen devam ediyor.
                    await channel.BasicNackAsync(
                        eventArgs.DeliveryTag,
                        multiple: false,
                        requeue: false,
                        cancellationToken: stoppingToken);

                    _logger.LogWarning(
                        "Ticket event is already being processed. TicketId: {TicketId}",
                        ticketEvent.TicketId);

                    return;
                }

                // Event işleme.
                _logger.LogInformation(
                    "Ticket created event received. TicketId: {TicketId}, CustomerId: {CustomerId}, Title: {Title}, CreatedAtUtc: {CreatedAtUtc}",
                    ticketEvent.TicketId,
                    ticketEvent.CustomerId,
                    ticketEvent.Title,
                    ticketEvent.CreatedAtUtc);

                // Başarılı işlem: completed olarak işaretle.
                await redisService.SetAsync(
                    idempotencyKey,
                    "completed",
                    ProcessedExpiration,
                    stoppingToken);

                processingCompleted = true;

                // RabbitMQ mesajını onayla.
                await channel.BasicAckAsync(
                    eventArgs.DeliveryTag,
                    multiple: false,
                    cancellationToken: stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                // İşlem tamamlanmadıysa idempotency kaydını kaldır.
                if (processingLockAcquired &&
                    !processingCompleted &&
                    idempotencyKey is not null)
                {
                    try
                    {
                        await redisService.RemoveAsync(
                            idempotencyKey,
                            stoppingToken);
                    }
                    catch (Exception redisException)
                    {
                        _logger.LogError(
                            redisException,
                            "Failed to remove idempotency key: {Key}",
                            idempotencyKey);
                    }
                }

                var retryCount = GetRetryCount(
                    eventArgs.BasicProperties);

                _logger.LogError(
                    exception,
                    "Ticket event processing failed. Retry count: {RetryCount}, DeliveryTag: {DeliveryTag}",
                    retryCount,
                    eventArgs.DeliveryTag);

                try
                {
                    if (retryCount >= MaxRetries)
                    {
                        await SendToDeadLetterQueueAsync(
                            channel,
                            eventArgs,
                            stoppingToken);

                        await channel.BasicAckAsync(
                            eventArgs.DeliveryTag,
                            multiple: false,
                            cancellationToken: stoppingToken);

                        _logger.LogWarning(
                            "Message sent to DLQ. MessageId: {MessageId}",
                            eventArgs.BasicProperties.MessageId);
                    }
                    else
                    {
                        await channel.BasicNackAsync(
                            eventArgs.DeliveryTag,
                            multiple: false,
                            requeue: false,
                            cancellationToken: stoppingToken);

                        _logger.LogInformation(
                            "Message scheduled for retry. Next retry: {NextRetry}",
                            retryCount + 1);
                    }
                }
                catch (OperationCanceledException)
                    when (stoppingToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception handlingException)
                {
                    _logger.LogCritical(
                        handlingException,
                        "Failed to handle ticket message failure. DeliveryTag: {DeliveryTag}",
                        eventArgs.DeliveryTag);

                    throw;
                }
            }
        };

        await channel.BasicConsumeAsync(
            queue: MainQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        _logger.LogInformation(
            "Ticket event consumer is listening on {QueueName}.",
            MainQueue);

        await Task.Delay(
            Timeout.Infinite,
            stoppingToken);
    }

    private async Task DeclareTopologyAsync(
        IChannel channel,
        CancellationToken cancellationToken)
    {
        // Main Exchange
        await channel.ExchangeDeclareAsync(
            exchange: MainExchange,
            type: ExchangeType.Direct,
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken);

        // Retry Exchange
        await channel.ExchangeDeclareAsync(
            exchange: RetryExchange,
            type: ExchangeType.Direct,
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken);

        // Dead Letter Exchange
        await channel.ExchangeDeclareAsync(
            exchange: DeadLetterExchange,
            type: ExchangeType.Direct,
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken);

        // Retry Queue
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

        // Dead Letter Queue
        await channel.QueueDeclareAsync(
            queue: DeadLetterQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: cancellationToken);

        await channel.QueueBindAsync(
            queue: DeadLetterQueue,
            exchange: DeadLetterExchange,
            routingKey: DeadLetterRoutingKey,
            cancellationToken: cancellationToken);

        // Main Queue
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
    }

    private async Task SendToDeadLetterQueueAsync(
        IChannel channel,
        BasicDeliverEventArgs eventArgs,
        CancellationToken cancellationToken)
    {
        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = eventArgs.BasicProperties.ContentType,
            MessageId = eventArgs.BasicProperties.MessageId,
            Type = eventArgs.BasicProperties.Type,
            Headers = eventArgs.BasicProperties.Headers
        };

        await channel.BasicPublishAsync(
            exchange: DeadLetterExchange,
            routingKey: DeadLetterRoutingKey,
            mandatory: true,
            basicProperties: properties,
            body: eventArgs.Body,
            cancellationToken: cancellationToken);
    }

    private static int GetRetryCount(
        IReadOnlyBasicProperties properties)
    {
        if (properties.Headers is null ||
            !properties.Headers.TryGetValue(
                "x-death",
                out var deathHeader) ||
            deathHeader is not IList<object> deaths)
        {
            return 0;
        }

        foreach (var death in deaths)
        {
            if (death is not IDictionary<string, object> deathEntry)
                continue;

            if (!deathEntry.TryGetValue(
                    "queue",
                    out var queueValue) ||
                queueValue is not byte[] queueBytes)
            {
                continue;
            }

            var queueName = Encoding.UTF8.GetString(queueBytes);

            if (queueName == MainQueue &&
                deathEntry.TryGetValue("count", out var countValue))
            {
                return Convert.ToInt32(countValue);
            }
        }

        return 0;
    }
}
