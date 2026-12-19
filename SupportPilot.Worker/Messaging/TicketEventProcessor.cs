using System.Text.Json;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Application.Events.Tickets;

namespace SupportPilot.Worker.Messaging;

public enum TicketEventProcessingResult
{
    Processed,
    Duplicate,
    AlreadyProcessing
}

public sealed class TicketEventProcessor
{
    private const string ProcessedKeyPrefix =
        "supportpilot:processed:ticket-created:";

    private static readonly TimeSpan ProcessingExpiration =
        TimeSpan.FromMinutes(5);

    private static readonly TimeSpan ProcessedExpiration =
        TimeSpan.FromDays(7);

    private readonly IRedisService _redisService;
    private readonly ILogger<TicketEventProcessor> _logger;

    public TicketEventProcessor(
        IRedisService redisService,
        ILogger<TicketEventProcessor> logger)
    {
        _redisService = redisService;
        _logger = logger;
    }

    public async Task<TicketEventProcessingResult> ProcessAsync(
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken = default)
    {
        string? idempotencyKey = null;
        string? lockToken = null;

        var processingLockAcquired = false;
        var processingCompleted = false;

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            var ticketEvent =
                JsonSerializer.Deserialize<TicketCreatedEvent>(
                    body.Span);

            if (ticketEvent is null)
            {
                throw new JsonException(
                    "TicketCreatedEvent could not be deserialized.");
            }

            idempotencyKey =
                $"{ProcessedKeyPrefix}{ticketEvent.TicketId}";

            var existingStatus = await _redisService.GetAsync(
                idempotencyKey,
                cancellationToken);

            if (existingStatus == "completed")
            {
                _logger.LogInformation(
                    "Duplicate ticket event detected. TicketId: {TicketId}",
                    ticketEvent.TicketId);

                return TicketEventProcessingResult.Duplicate;
            }

            lockToken = Guid.NewGuid().ToString("N");

            processingLockAcquired =
                await _redisService.SetIfNotExistsAsync(
                    idempotencyKey,
                    lockToken,
                    ProcessingExpiration,
                    cancellationToken);

            if (!processingLockAcquired)
            {
                existingStatus = await _redisService.GetAsync(
                    idempotencyKey,
                    cancellationToken);

                if (existingStatus == "completed")
                {
                    _logger.LogInformation(
                        "Duplicate ticket event detected. TicketId: {TicketId}",
                        ticketEvent.TicketId);

                    return TicketEventProcessingResult.Duplicate;
                }

                _logger.LogWarning(
                    "Ticket event is already being processed. TicketId: {TicketId}",
                    ticketEvent.TicketId);

                return TicketEventProcessingResult.AlreadyProcessing;
            }

            _logger.LogInformation(
                "Ticket created event received. TicketId: {TicketId}, CustomerId: {CustomerId}, Title: {Title}, CreatedAtUtc: {CreatedAtUtc}",
                ticketEvent.TicketId,
                ticketEvent.CustomerId,
                ticketEvent.Title,
                ticketEvent.CreatedAtUtc);

            var completed =
                await _redisService.CompleteIfValueMatchesAsync(
                    idempotencyKey,
                    lockToken,
                    ProcessedExpiration,
                    cancellationToken);

            if (!completed)
            {
                throw new InvalidOperationException(
                    $"Ticket event processing lock was lost. TicketId: {ticketEvent.TicketId}");
            }

            processingCompleted = true;

            return TicketEventProcessingResult.Processed;
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            if (processingLockAcquired &&
                !processingCompleted &&
                idempotencyKey is not null &&
                lockToken is not null)
            {
                try
                {
                    await _redisService.RemoveIfValueMatchesAsync(
                        idempotencyKey,
                        lockToken,
                        cancellationToken);
                }
                catch (Exception redisException)
                {
                    _logger.LogError(
                        redisException,
                        "Failed to remove owned idempotency lock. Key: {Key}",
                        idempotencyKey);
                }
            }

            throw;
        }
    }
}
