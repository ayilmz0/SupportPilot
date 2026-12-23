using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Application.Events.Tickets;
using SupportPilot.Application.Features.AI.Analysis;
using SupportPilot.Infrastructure.AI;
using SupportPilot.Worker.Messaging;

namespace SupportPilot.Tests.Worker.Messaging;

public sealed class TicketEventProcessorTests
{
    private readonly IRedisService _redisService;
    private readonly IMessagePublisher _messagePublisher;
    private readonly ILogger<TicketEventProcessor> _logger;
    private readonly IAnalyzeAndAssignTicketService _analysisService;
    private readonly TicketEventProcessor _processor;
    private readonly TicketCreatedEvent _ticketEvent;

    public TicketEventProcessorTests()
    {
        _redisService = Substitute.For<IRedisService>();
        _messagePublisher = Substitute.For<IMessagePublisher>();
        _logger = Substitute.For<ILogger<TicketEventProcessor>>();
        _analysisService = Substitute.For<IAnalyzeAndAssignTicketService>();

        _analysisService
            .ExecuteAsync(
                Arg.Any<Guid>(),
                Arg.Any<double>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(
                new TicketAutoAssignmentOutcome(
                    TicketAutoAssignmentStatus.Skipped,
                    "Test: skipped.")));

        _processor = new TicketEventProcessor(
            _redisService,
            _messagePublisher,
            _logger,
            _analysisService,
            Options.Create(new OpenRouterSettings
            {
                MinimumConfidence = 0.75
            }));

        _ticketEvent = new TicketCreatedEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Test ticket",
            DateTime.UtcNow);
    }

    private byte[] SerializeEvent()
    {
        return JsonSerializer.SerializeToUtf8Bytes(_ticketEvent);
    }

    private string GetIdempotencyKey()
    {
        return $"supportpilot:processed:ticket-created:{_ticketEvent.TicketId}";
    }

    private void SetupSuccessfulRedisProcessing()
    {
        _redisService
            .GetAsync(GetIdempotencyKey(), Arg.Any<CancellationToken>())
            .Returns((string?)null);

        _redisService
            .SetIfNotExistsAsync(
                GetIdempotencyKey(),
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>())
            .Returns(true);

        _redisService
            .CompleteIfValueMatchesAsync(
                GetIdempotencyKey(),
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>())
            .Returns(true);
    }

    [Fact]
    public async Task ProcessAsync_NewEvent_ShouldReturnProcessed()
    {
        SetupSuccessfulRedisProcessing();

        var result = await _processor.ProcessAsync(SerializeEvent());

        Assert.Equal(TicketEventProcessingResult.Processed, result);

        await _redisService.Received(1).SetIfNotExistsAsync(
            GetIdempotencyKey(),
            Arg.Is<string>(token =>
                !string.IsNullOrWhiteSpace(token)),
            Arg.Any<TimeSpan>(),
            Arg.Any<CancellationToken>());

        await _analysisService.Received(1).ExecuteAsync(
            _ticketEvent.TicketId,
            0.75,
            Arg.Any<CancellationToken>());

        await _redisService.Received(1).CompleteIfValueMatchesAsync(
            GetIdempotencyKey(),
            Arg.Is<string>(token =>
                !string.IsNullOrWhiteSpace(token)),
            TimeSpan.FromDays(7),
            Arg.Any<CancellationToken>());

        await _messagePublisher.DidNotReceive()
            .PublishAsync(
                Arg.Any<TicketAssignedEvent>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>());

        await _redisService.DidNotReceive().SetAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<TimeSpan>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_AssignedTicket_ShouldPublishAssignmentEvent()
    {
        SetupSuccessfulRedisProcessing();

        var agentId = Guid.NewGuid();
        var departmentId = Guid.NewGuid();

        _analysisService
            .ExecuteAsync(
                _ticketEvent.TicketId,
                0.75,
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(
                new TicketAutoAssignmentOutcome(
                    TicketAutoAssignmentStatus.Assigned,
                    "AI assignment successful.",
                    0.95,
                    departmentId,
                    agentId)));

        var result = await _processor.ProcessAsync(SerializeEvent());

        Assert.Equal(TicketEventProcessingResult.Processed, result);

        await _messagePublisher.Received(1).PublishAsync(
            Arg.Is<TicketAssignedEvent>(assignedEvent =>
                assignedEvent.TicketId == _ticketEvent.TicketId &&
                assignedEvent.AgentId == agentId &&
                assignedEvent.DepartmentId == departmentId &&
                assignedEvent.TicketTitle == _ticketEvent.Title),
            "ticket.assigned",
            Arg.Any<CancellationToken>());

        await _redisService.Received(1).CompleteIfValueMatchesAsync(
            GetIdempotencyKey(),
            Arg.Any<string>(),
            TimeSpan.FromDays(7),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_AssignedTicketWithMissingIds_ShouldThrowAndRemoveLock()
    {
        SetupSuccessfulRedisProcessing();

        _analysisService
            .ExecuteAsync(
                _ticketEvent.TicketId,
                0.75,
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(
                new TicketAutoAssignmentOutcome(
                    TicketAutoAssignmentStatus.Assigned,
                    "Invalid assignment.",
                    0.95)));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _processor.ProcessAsync(SerializeEvent()));

        await _messagePublisher.DidNotReceive()
            .PublishAsync(
                Arg.Any<TicketAssignedEvent>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>());

        await _redisService.Received(1).RemoveIfValueMatchesAsync(
            GetIdempotencyKey(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_CompletedEvent_ShouldReturnDuplicate()
    {
        _redisService
            .GetAsync(GetIdempotencyKey(), Arg.Any<CancellationToken>())
            .Returns("completed");

        var result = await _processor.ProcessAsync(SerializeEvent());

        Assert.Equal(TicketEventProcessingResult.Duplicate, result);

        await _analysisService.DidNotReceive().ExecuteAsync(
            Arg.Any<Guid>(),
            Arg.Any<double>(),
            Arg.Any<CancellationToken>());

        await _messagePublisher.DidNotReceive()
            .PublishAsync(
                Arg.Any<TicketAssignedEvent>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>());

        await _redisService.DidNotReceive().SetAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<TimeSpan>(),
            Arg.Any<CancellationToken>());

        await _redisService.DidNotReceive().SetIfNotExistsAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<TimeSpan>(),
            Arg.Any<CancellationToken>());

        await _redisService.DidNotReceive().CompleteIfValueMatchesAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<TimeSpan>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_ProcessingLockNotAcquired_ShouldReturnAlreadyProcessing()
    {
        _redisService
            .GetAsync(GetIdempotencyKey(), Arg.Any<CancellationToken>())
            .Returns((string?)null, "processing");

        _redisService
            .SetIfNotExistsAsync(
                GetIdempotencyKey(),
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await _processor.ProcessAsync(SerializeEvent());

        Assert.Equal(
            TicketEventProcessingResult.AlreadyProcessing,
            result);

        await _analysisService.DidNotReceive().ExecuteAsync(
            Arg.Any<Guid>(),
            Arg.Any<double>(),
            Arg.Any<CancellationToken>());

        await _messagePublisher.DidNotReceive()
            .PublishAsync(
                Arg.Any<TicketAssignedEvent>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>());

        await _redisService.DidNotReceive().SetAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<TimeSpan>(),
            Arg.Any<CancellationToken>());

        await _redisService.DidNotReceive().CompleteIfValueMatchesAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<TimeSpan>(),
            Arg.Any<CancellationToken>());

        await _redisService.DidNotReceive().RemoveIfValueMatchesAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_WhenCompletingFails_ShouldRemoveOwnedProcessingLock()
    {
        _redisService
            .GetAsync(GetIdempotencyKey(), Arg.Any<CancellationToken>())
            .Returns((string?)null);

        _redisService
            .SetIfNotExistsAsync(
                GetIdempotencyKey(),
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>())
            .Returns(true);

        _redisService
            .CompleteIfValueMatchesAsync(
                GetIdempotencyKey(),
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromException<bool>(
                new InvalidOperationException("Redis unavailable.")));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _processor.ProcessAsync(SerializeEvent()));

        await _analysisService.Received(1).ExecuteAsync(
            _ticketEvent.TicketId,
            0.75,
            Arg.Any<CancellationToken>());

        await _redisService.Received(1).RemoveIfValueMatchesAsync(
            GetIdempotencyKey(),
            Arg.Is<string>(token =>
                !string.IsNullOrWhiteSpace(token)),
            Arg.Any<CancellationToken>());

        await _redisService.DidNotReceive().RemoveAsync(
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_WhenLockOwnershipIsLost_ShouldThrowAndNotOverwriteOtherLock()
    {
        _redisService
            .GetAsync(GetIdempotencyKey(), Arg.Any<CancellationToken>())
            .Returns((string?)null);

        _redisService
            .SetIfNotExistsAsync(
                GetIdempotencyKey(),
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>())
            .Returns(true);

        _redisService
            .CompleteIfValueMatchesAsync(
                GetIdempotencyKey(),
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>())
            .Returns(false);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _processor.ProcessAsync(SerializeEvent()));

        Assert.Contains("lock was lost", exception.Message);

        await _redisService.Received(1).RemoveIfValueMatchesAsync(
            GetIdempotencyKey(),
            Arg.Is<string>(token =>
                !string.IsNullOrWhiteSpace(token)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_InvalidJson_ShouldThrowJsonException()
    {
        await Assert.ThrowsAsync<JsonException>(
            () => _processor.ProcessAsync(
                Encoding.UTF8.GetBytes("{invalid json")));
    }

    [Fact]
    public async Task ProcessAsync_NullJson_ShouldThrowJsonException()
    {
        var body = Encoding.UTF8.GetBytes("null");

        await Assert.ThrowsAsync<JsonException>(
            () => _processor.ProcessAsync(body));
    }

    [Fact]
    public async Task ProcessAsync_WhenRedisGetFails_ShouldThrowException()
    {
        _redisService
            .GetAsync(GetIdempotencyKey(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<string?>(
                new InvalidOperationException("Redis unavailable.")));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _processor.ProcessAsync(SerializeEvent()));

        await _analysisService.DidNotReceive().ExecuteAsync(
            Arg.Any<Guid>(),
            Arg.Any<double>(),
            Arg.Any<CancellationToken>());

        await _redisService.DidNotReceive().RemoveIfValueMatchesAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessAsync_WhenCancellationRequested_ShouldThrowOperationCanceledException()
    {
        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _processor.ProcessAsync(
                SerializeEvent(),
                cancellationTokenSource.Token));
    }

    [Fact]
    public async Task ProcessAsync_WhenAiAnalysisFails_ShouldRemoveOwnedLockAndThrow()
    {
        _redisService
            .GetAsync(GetIdempotencyKey(), Arg.Any<CancellationToken>())
            .Returns((string?)null);

        _redisService
            .SetIfNotExistsAsync(
                GetIdempotencyKey(),
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>())
            .Returns(true);

        _analysisService
            .ExecuteAsync(
                _ticketEvent.TicketId,
                0.75,
                Arg.Any<CancellationToken>())
            .Returns(Task.FromException<TicketAutoAssignmentOutcome>(
                new InvalidOperationException("AI service unavailable.")));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _processor.ProcessAsync(SerializeEvent()));

        await _redisService.DidNotReceive().CompleteIfValueMatchesAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<TimeSpan>(),
            Arg.Any<CancellationToken>());

        await _redisService.Received(1).RemoveIfValueMatchesAsync(
            GetIdempotencyKey(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }
}
