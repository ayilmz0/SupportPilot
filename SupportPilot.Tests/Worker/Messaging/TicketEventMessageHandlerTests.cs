using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Application.Events.Tickets;
using SupportPilot.Worker.Messaging;
using Xunit;
using SupportPilot.Infrastructure.AI;
using SupportPilot.Application.Features.AI.Analysis;

namespace SupportPilot.Tests.Worker.Messaging;

public sealed class TicketEventMessageHandlerTests
{
    private const string DeadLetterExchange =
        "supportpilot.ticket.dlx";

    private const string DeadLetterRoutingKey =
        "ticket.dead";

    private readonly IRedisService _redisService;
    private readonly IMessagePublisher _messagePublisher;
    private readonly ITicketEventMessageAcknowledger _acknowledger;
    private readonly IChannel _channel;
    private readonly TicketEventMessageHandler _handler;
    private readonly ServiceProvider _serviceProvider;
    private readonly IAnalyzeAndAssignTicketService _analyzeAndAssignTicketService;

    public TicketEventMessageHandlerTests()
    {
        _redisService = Substitute.For<IRedisService>();
        _messagePublisher = Substitute.For<IMessagePublisher>();

        _acknowledger =
            Substitute.For<ITicketEventMessageAcknowledger>();

        _channel = Substitute.For<IChannel>();

        _analyzeAndAssignTicketService =
            Substitute.For<IAnalyzeAndAssignTicketService>();

        _analyzeAndAssignTicketService.ExecuteAsync(
                Arg.Any<Guid>(),
                Arg.Any<double>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(
                new TicketAutoAssignmentOutcome(
                    TicketAutoAssignmentStatus.Skipped,
                    "Test AI processing skipped.")));

        var services = new ServiceCollection();

        services.AddLogging();

        services.AddSingleton(_redisService);
        services.AddSingleton(_messagePublisher);
        services.AddSingleton(_analyzeAndAssignTicketService);

        services.Configure<OpenRouterSettings>(options =>
        {
            options.ApiKey = "test-api-key";
            options.Model = "test-model";
            options.BaseUrl = "https://openrouter.ai/api/v1/";
            options.MinimumConfidence = 0.75;
            options.TimeoutSeconds = 60;
        });

        services.AddScoped<TicketEventProcessor>();

        _serviceProvider = services.BuildServiceProvider();

        var scopeFactory =
            _serviceProvider.GetRequiredService<IServiceScopeFactory>();

        _handler = new TicketEventMessageHandler(
            scopeFactory,
            new TicketEventFailureHandler(),
            _acknowledger,
            NullLogger<TicketEventMessageHandler>.Instance);
    }

    [Fact]
    public async Task HandleAsync_WhenProcessed_ShouldAcknowledgeMessage()
    {
        // Arrange
        SetupRedisForProcessing();

        var eventArgs = CreateEventArgs();

        // Act
        await _handler.HandleAsync(
            _channel,
            eventArgs,
            CancellationToken.None);

        // Assert
        await _acknowledger.Received(1).AcknowledgeAsync(
            _channel,
            eventArgs.DeliveryTag,
            Arg.Any<CancellationToken>());

        await _acknowledger.DidNotReceive().RejectAsync(
            Arg.Any<IChannel>(),
            Arg.Any<ulong>(),
            Arg.Any<bool>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenDuplicate_ShouldAcknowledgeMessage()
    {
        // Arrange
        _redisService.GetAsync(
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns("completed");

        var eventArgs = CreateEventArgs();

        // Act
        await _handler.HandleAsync(
            _channel,
            eventArgs,
            CancellationToken.None);

        // Assert
        await _acknowledger.Received(1).AcknowledgeAsync(
            _channel,
            eventArgs.DeliveryTag,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenAlreadyProcessing_ShouldRejectWithoutRequeue()
    {
        // Arrange
        _redisService.GetAsync(
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(
                (string?)null,
                "processing");

        _redisService.SetIfNotExistsAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>())
            .Returns(false);

        var eventArgs = CreateEventArgs();

        // Act
        await _handler.HandleAsync(
            _channel,
            eventArgs,
            CancellationToken.None);

        // Assert
        await _acknowledger.Received(1).RejectAsync(
            _channel,
            eventArgs.DeliveryTag,
            false,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenProcessingFailsAndRetryAllowed_ShouldRejectWithoutRequeue()
    {
        // Arrange
        var eventArgs = CreateEventArgs(
            body: Encoding.UTF8.GetBytes("invalid-json"));

        // Act
        await _handler.HandleAsync(
            _channel,
            eventArgs,
            CancellationToken.None);

        // Assert
        await _acknowledger.Received(1).RejectAsync(
            _channel,
            eventArgs.DeliveryTag,
            false,
            Arg.Any<CancellationToken>());

        await _acknowledger.DidNotReceive().AcknowledgeAsync(
            Arg.Any<IChannel>(),
            Arg.Any<ulong>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenRetryLimitReached_ShouldPublishToDlqAndAcknowledge()
    {
        // Arrange
        var eventArgs = CreateEventArgs(
            body: Encoding.UTF8.GetBytes("invalid-json"),
            retryCount: 3);

        // Act
        await _handler.HandleAsync(
            _channel,
            eventArgs,
            CancellationToken.None);

        // Assert
        await _channel.Received(1).BasicPublishAsync(
            DeadLetterExchange,
            DeadLetterRoutingKey,
            true,
            Arg.Any<BasicProperties>(),
            Arg.Any<ReadOnlyMemory<byte>>(),
            Arg.Any<CancellationToken>());

        await _acknowledger.Received(1).AcknowledgeAsync(
            _channel,
            eventArgs.DeliveryTag,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenDeadLetterPublishFails_ShouldNotAcknowledgeMessage()
    {
        // Arrange
        var eventArgs = CreateEventArgs(
            body: Encoding.UTF8.GetBytes("invalid-json"),
            retryCount: 3);

        _channel.BasicPublishAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<bool>(),
                Arg.Any<BasicProperties>(),
                Arg.Any<ReadOnlyMemory<byte>>(),
                Arg.Any<CancellationToken>())
            .Returns<ValueTask>(_ =>
                ValueTask.FromException(
                    new InvalidOperationException(
                        "RabbitMQ publish failed.")));

        // Act
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _handler.HandleAsync(
                _channel,
                eventArgs,
                CancellationToken.None));

        // Assert
        await _acknowledger.DidNotReceive().AcknowledgeAsync(
            Arg.Any<IChannel>(),
            Arg.Any<ulong>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenCancellationRequested_ShouldThrowOperationCanceledException()
    {
        // Arrange
        using var cancellationTokenSource =
            new CancellationTokenSource();

        await cancellationTokenSource.CancelAsync();

        var eventArgs = CreateEventArgs();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _handler.HandleAsync(
                _channel,
                eventArgs,
                cancellationTokenSource.Token));

        await _acknowledger.DidNotReceive().AcknowledgeAsync(
            Arg.Any<IChannel>(),
            Arg.Any<ulong>(),
            Arg.Any<CancellationToken>());

        await _acknowledger.DidNotReceive().RejectAsync(
            Arg.Any<IChannel>(),
            Arg.Any<ulong>(),
            Arg.Any<bool>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenAcknowledgeFails_ShouldNotRejectMessage()
    {
        // Arrange
        SetupRedisForProcessing();

        var eventArgs = CreateEventArgs();

        var failingAcknowledger = new FailingAcknowledger();

        var handler = new TicketEventMessageHandler(
            _serviceProvider.GetRequiredService<IServiceScopeFactory>(),
            new TicketEventFailureHandler(),
            failingAcknowledger,
            NullLogger<TicketEventMessageHandler>.Instance);

        // Act
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => handler.HandleAsync(
                _channel,
                eventArgs,
                CancellationToken.None));

        // Assert
        Assert.Equal(1, failingAcknowledger.AcknowledgeCallCount);
        Assert.Equal(0, failingAcknowledger.RejectCallCount);
    }

    private void SetupRedisForProcessing()
    {
        _redisService.GetAsync(
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns((string?)null);

        _redisService.SetIfNotExistsAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>())
            .Returns(true);

        _redisService.CompleteIfValueMatchesAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>())
            .Returns(true);
    }

    private static BasicDeliverEventArgs CreateEventArgs(
        byte[]? body = null,
        int retryCount = 0)
    {
        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json",
            MessageId = Guid.NewGuid().ToString(),
            Type = nameof(TicketCreatedEvent)
        };

        if (retryCount > 0)
        {
            properties.Headers =
                new Dictionary<string, object?>
                {
                    ["x-death"] = new List<object>
                    {
                        new Dictionary<string, object>
                        {
                            ["queue"] = Encoding.UTF8.GetBytes(
                                "supportpilot.ticket.created.v2"),
                            ["count"] = (long)retryCount
                        }
                    }
                };
        }

        body ??= JsonSerializer.SerializeToUtf8Bytes(
            new TicketCreatedEvent(
                Guid.NewGuid(),
                Guid.NewGuid(),
                "Test ticket",
                DateTime.UtcNow));

        return new BasicDeliverEventArgs(
            "test-consumer",
            1,
            false,
            string.Empty,
            "ticket.created",
            properties,
            body);
    }

    private sealed class FailingAcknowledger
        : ITicketEventMessageAcknowledger
    {
        public int AcknowledgeCallCount { get; private set; }

        public int RejectCallCount { get; private set; }

        public ValueTask AcknowledgeAsync(
            IChannel channel,
            ulong deliveryTag,
            CancellationToken cancellationToken)
        {
            AcknowledgeCallCount++;

            return ValueTask.FromException(
                new InvalidOperationException("ACK failed."));
        }

        public ValueTask RejectAsync(
            IChannel channel,
            ulong deliveryTag,
            bool requeue,
            CancellationToken cancellationToken)
        {
            RejectCallCount++;

            return ValueTask.CompletedTask;
        }
    }
}
