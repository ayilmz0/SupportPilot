using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace SupportPilot.WebAPI.Services;

public sealed class TicketAssignedNotificationFailureHandler : ITicketAssignedNotificationFailureHandler
{
    private const int MaxRetries = 3;

    private const string DeadLetterExchange =
        "supportpilot.ticket.assigned.dlx";

    private const string DeadLetterRoutingKey =
        "ticket.assigned.dead";

    private readonly ILogger<TicketAssignedNotificationFailureHandler> _logger;

    public TicketAssignedNotificationFailureHandler(
        ILogger<TicketAssignedNotificationFailureHandler> logger)
    {
        _logger = logger;
    }

    public async Task HandleAsync(
        IChannel channel,
        BasicDeliverEventArgs eventArgs,
        Exception exception,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentNullException.ThrowIfNull(eventArgs);
        ArgumentNullException.ThrowIfNull(exception);

        cancellationToken.ThrowIfCancellationRequested();

        var retryCount =
            TicketAssignedNotificationRetryCounter.GetRetryCount(
                eventArgs.BasicProperties);

        _logger.LogError(
            exception,
            "Assignment notification failed. RetryCount: {RetryCount}, DeliveryTag: {DeliveryTag}",
            retryCount,
            eventArgs.DeliveryTag);

        if (retryCount >= MaxRetries)
        {
            await SendToDeadLetterQueueAsync(
                channel,
                eventArgs,
                cancellationToken);

            await channel.BasicAckAsync(
                eventArgs.DeliveryTag,
                multiple: false,
                cancellationToken: cancellationToken);

            _logger.LogWarning(
                "Assignment notification moved to DLQ. MessageId: {MessageId}",
                eventArgs.BasicProperties.MessageId);

            return;
        }

        await channel.BasicNackAsync(
            eventArgs.DeliveryTag,
            multiple: false,
            requeue: false,
            cancellationToken: cancellationToken);

        _logger.LogInformation(
            "Assignment notification scheduled for retry. NextRetry: {NextRetry}",
            retryCount + 1);
    }

    private async Task SendToDeadLetterQueueAsync(
        IChannel channel,
        BasicDeliverEventArgs eventArgs,
        CancellationToken cancellationToken)
    {
        var headers = eventArgs.BasicProperties.Headers is null
            ? new Dictionary<string, object?>()
            : new Dictionary<string, object?>(
                eventArgs.BasicProperties.Headers);

        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = eventArgs.BasicProperties.ContentType,
            MessageId = eventArgs.BasicProperties.MessageId,
            Type = eventArgs.BasicProperties.Type,
            Headers = headers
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