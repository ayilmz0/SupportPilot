using System.Text.Json;
using Microsoft.Extensions.Logging;
using NSubstitute;
using SupportPilot.Application.Events.Tickets;
using SupportPilot.WebAPI.Services;
using Xunit;

namespace SupportPilot.Tests.WebAPI.Services;

public sealed class TicketAssignedNotificationHandlerTests
{
    private readonly IRealtimeNotificationService _notificationService;
    private readonly ILogger<TicketAssignedNotificationHandler> _logger;
    private readonly TicketAssignedNotificationHandler _handler;

    public TicketAssignedNotificationHandlerTests()
    {
        _notificationService =
            Substitute.For<IRealtimeNotificationService>();

        _logger =
            Substitute.For<ILogger<TicketAssignedNotificationHandler>>();

        _handler = new TicketAssignedNotificationHandler(
            _notificationService,
            _logger);
    }

    [Fact]
    public async Task HandleAsync_ValidEvent_ShouldSendNotificationToAssignedAgent()
    {
        // Arrange
        var ticketId = Guid.NewGuid();
        var agentId = Guid.NewGuid();
        var departmentId = Guid.NewGuid();

        var assignedEvent = new TicketAssignedEvent(
            ticketId,
            agentId,
            departmentId,
            "Login problem",
            DateTime.UtcNow);

        var body = JsonSerializer.SerializeToUtf8Bytes(
            assignedEvent);

        // Act
        await _handler.HandleAsync(body);

        // Assert
        await _notificationService.Received(1).SendToUserAsync(
            agentId.ToString(),
            "New Ticket Assigned",
            "Ticket 'Login problem' has been automatically assigned to you.",
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_EmptyBody_ShouldThrowJsonException()
    {
        // Arrange
        var body = ReadOnlyMemory<byte>.Empty;

        // Act & Assert
        await Assert.ThrowsAsync<JsonException>(
            () => _handler.HandleAsync(body));

        await _notificationService.DidNotReceive()
            .SendToUserAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_InvalidAgentId_ShouldThrowJsonException()
    {
        // Arrange
        var assignedEvent = new TicketAssignedEvent(
            Guid.NewGuid(),
            Guid.Empty,
            Guid.NewGuid(),
            "Login problem",
            DateTime.UtcNow);

        var body = JsonSerializer.SerializeToUtf8Bytes(
            assignedEvent);

        // Act & Assert
        await Assert.ThrowsAsync<JsonException>(
            () => _handler.HandleAsync(body));

        await _notificationService.DidNotReceive()
            .SendToUserAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_InvalidTicketId_ShouldThrowJsonException()
    {
        // Arrange
        var assignedEvent = new TicketAssignedEvent(
            Guid.Empty,
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Login problem",
            DateTime.UtcNow);

        var body = JsonSerializer.SerializeToUtf8Bytes(
            assignedEvent);

        // Act & Assert
        await Assert.ThrowsAsync<JsonException>(
            () => _handler.HandleAsync(body));

        await _notificationService.DidNotReceive()
            .SendToUserAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_EmptyTitle_ShouldThrowJsonException()
    {
        // Arrange
        var assignedEvent = new TicketAssignedEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            " ",
            DateTime.UtcNow);

        var body = JsonSerializer.SerializeToUtf8Bytes(
            assignedEvent);

        // Act & Assert
        await Assert.ThrowsAsync<JsonException>(
            () => _handler.HandleAsync(body));

        await _notificationService.DidNotReceive()
            .SendToUserAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_CancelledToken_ShouldThrowOperationCanceledException()
    {
        // Arrange
        using var cancellationTokenSource =
            new CancellationTokenSource();

        await cancellationTokenSource.CancelAsync();

        var assignedEvent = new TicketAssignedEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Login problem",
            DateTime.UtcNow);

        var body = JsonSerializer.SerializeToUtf8Bytes(
            assignedEvent);

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _handler.HandleAsync(
                body,
                cancellationTokenSource.Token));

        await _notificationService.DidNotReceive()
            .SendToUserAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_NotificationServiceFails_ShouldPropagateException()
    {
        // Arrange
        var assignedEvent = new TicketAssignedEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Login problem",
            DateTime.UtcNow);

        var body = JsonSerializer.SerializeToUtf8Bytes(
            assignedEvent);

        _notificationService.SendToUserAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns<Task>(_ =>
                throw new InvalidOperationException(
                    "SignalR connection failed."));

        // Act & Assert
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _handler.HandleAsync(body));

        Assert.Equal(
            "SignalR connection failed.",
            exception.Message);
    }
}
