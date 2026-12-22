using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace SupportPilot.Worker.Messaging;

public sealed class TicketEventMessageHandler
{
    private const string DeadLetterExchange =
        "supportpilot.ticket.dlx";

    private const string DeadLetterRoutingKey =
        "ticket.dead";

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TicketEventFailureHandler _failureHandler;
    private readonly ITicketEventMessageAcknowledger _acknowledger;
    private readonly ILogger<TicketEventMessageHandler> _logger;

    public TicketEventMessageHandler(
        IServiceScopeFactory scopeFactory,
        TicketEventFailureHandler failureHandler,
        ITicketEventMessageAcknowledger acknowledger,
        ILogger<TicketEventMessageHandler> logger)
    {
        _scopeFactory = scopeFactory;
        _failureHandler = failureHandler;
        _acknowledger = acknowledger;
        _logger = logger;
    }

    public async Task HandleAsync(
        IChannel channel,
        BasicDeliverEventArgs eventArgs,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        TicketEventProcessingResult result;

        // 1. Process message
        try
        {
            using var scope = _scopeFactory.CreateScope();

            var processor = scope.ServiceProvider
                .GetRequiredService<TicketEventProcessor>();

            result = await processor.ProcessAsync(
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

        // 2. Acknowledge or reject message
        // These operations are intentionally outside the processing try-catch.
        switch (result)
        {
            case TicketEventProcessingResult.Processed:
            case TicketEventProcessingResult.Duplicate:

                await _acknowledger.AcknowledgeAsync(
                    channel,
                    eventArgs.DeliveryTag,
                    cancellationToken);

                break;

            case TicketEventProcessingResult.AlreadyProcessing:

                await _acknowledger.RejectAsync(
                    channel,
                    eventArgs.DeliveryTag,
                    requeue: false,
                    cancellationToken);

                _logger.LogWarning(
                    "Ticket event is already being processed. DeliveryTag: {DeliveryTag}",
                    eventArgs.DeliveryTag);

                break;

            default:
                throw new InvalidOperationException(
                    $"Unknown processing result: {result}");
        }
    }

    private async Task HandleFailureAsync(
        IChannel channel,
        BasicDeliverEventArgs eventArgs,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var retryCount = TicketEventRetryCounter.GetRetryCount(
            eventArgs.BasicProperties);

        _logger.LogError(
            exception,
            "Ticket event processing failed. Retry count: {RetryCount}, DeliveryTag: {DeliveryTag}",
            retryCount,
            eventArgs.DeliveryTag);

        try
        {
            var action = _failureHandler.GetAction(retryCount);

            if (action == TicketEventFailureAction.DeadLetter)
            {
                await SendToDeadLetterQueueAsync(
                    channel,
                    eventArgs,
                    cancellationToken);

                await _acknowledger.AcknowledgeAsync(
                    channel,
                    eventArgs.DeliveryTag,
                    cancellationToken);

                _logger.LogWarning(
                    "Message sent to DLQ. MessageId: {MessageId}",
                    eventArgs.BasicProperties.MessageId);
            }
            else
            {
                await _acknowledger.RejectAsync(
                    channel,
                    eventArgs.DeliveryTag,
                    requeue: false,
                    cancellationToken);

                _logger.LogInformation(
                    "Message scheduled for retry. Next retry: {NextRetry}",
                    retryCount + 1);
            }
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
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
}
