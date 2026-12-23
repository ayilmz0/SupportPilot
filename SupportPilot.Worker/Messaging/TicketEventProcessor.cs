using System.Text.Json;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Application.Events.Tickets;
using Microsoft.Extensions.Options;
using SupportPilot.Application.Features.AI.Analysis;
using SupportPilot.Infrastructure.AI;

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

    private const string TicketAssignedRoutingKey =
        "ticket.assigned";

    private static readonly TimeSpan ProcessingExpiration =
        TimeSpan.FromMinutes(5);

    private static readonly TimeSpan ProcessedExpiration =
        TimeSpan.FromDays(7);

    private readonly IRedisService _redisService;
    private readonly IMessagePublisher _messagePublisher;
    private readonly ILogger<TicketEventProcessor> _logger;
    private readonly IAnalyzeAndAssignTicketService _analyzeAndAssignTicketService;
    private readonly OpenRouterSettings _openRouterSettings;

    public TicketEventProcessor(
        IRedisService redisService,
        IMessagePublisher messagePublisher,
        ILogger<TicketEventProcessor> logger,
        IAnalyzeAndAssignTicketService analyzeAndAssignTicketService,
        IOptions<OpenRouterSettings> openRouterOptions)
    {
        _redisService = redisService;
        _messagePublisher = messagePublisher;
        _logger = logger;
        _analyzeAndAssignTicketService = analyzeAndAssignTicketService;
        _openRouterSettings = openRouterOptions.Value;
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

            var outcome =
                await _analyzeAndAssignTicketService.ExecuteAsync(
                    ticketEvent.TicketId,
                    _openRouterSettings.MinimumConfidence,
                    cancellationToken);

            switch (outcome.Status)
            {
                case TicketAutoAssignmentStatus.Assigned:

                    if (!outcome.AgentId.HasValue ||
                        !outcome.DepartmentId.HasValue)
                    {
                        throw new InvalidOperationException(
                            $"Assignment succeeded but AgentId or DepartmentId is missing. TicketId: {ticketEvent.TicketId}");
                    }

                    var assignedEvent = new TicketAssignedEvent(
                        ticketEvent.TicketId,
                        outcome.AgentId.Value,
                        outcome.DepartmentId.Value,
                        ticketEvent.Title,
                        DateTime.UtcNow);

                    await _messagePublisher.PublishAsync(
                        assignedEvent,
                        TicketAssignedRoutingKey,
                        cancellationToken);

                    _logger.LogInformation(
                        "Ticket analyzed, assigned and notification event published. TicketId: {TicketId}, DepartmentId: {DepartmentId}, AgentId: {AgentId}, Confidence: {Confidence}",
                        ticketEvent.TicketId,
                        outcome.DepartmentId,
                        outcome.AgentId,
                        outcome.Confidence);

                    break;

                case TicketAutoAssignmentStatus.NeedsHumanReview:

                    _logger.LogWarning(
                        "Ticket requires human review. TicketId: {TicketId}, Reason: {Reason}, Confidence: {Confidence}",
                        ticketEvent.TicketId,
                        outcome.Message,
                        outcome.Confidence);

                    break;

                case TicketAutoAssignmentStatus.Skipped:

                    _logger.LogInformation(
                        "Ticket AI processing skipped. TicketId: {TicketId}, Reason: {Reason}",
                        ticketEvent.TicketId,
                        outcome.Message);

                    break;

                default:

                    throw new InvalidOperationException(
                        "Unknown ticket auto-assignment status.");
            }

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
