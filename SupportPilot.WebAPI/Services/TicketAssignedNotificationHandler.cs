using System.Text.Json;
using SupportPilot.Application.Events.Tickets;

namespace SupportPilot.WebAPI.Services;

public sealed class TicketAssignedNotificationHandler
{
    private readonly IRealtimeNotificationService _notificationService;
    private readonly ILogger<TicketAssignedNotificationHandler> _logger;

    public TicketAssignedNotificationHandler(
        IRealtimeNotificationService notificationService,
        ILogger<TicketAssignedNotificationHandler> logger)
    {
        _notificationService = notificationService;
        _logger = logger;
    }

    public async Task HandleAsync(
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var assignedEvent =
            JsonSerializer.Deserialize<TicketAssignedEvent>(
                body.Span);

        if (assignedEvent is null)
        {
            throw new JsonException(
                "TicketAssignedEvent could not be deserialized.");
        }

        if (assignedEvent.AgentId == Guid.Empty ||
            assignedEvent.TicketId == Guid.Empty ||
            string.IsNullOrWhiteSpace(assignedEvent.TicketTitle))
        {
            throw new JsonException(
                "TicketAssignedEvent contains invalid required fields.");
        }

        await _notificationService.SendToUserAsync(
            assignedEvent.AgentId.ToString(),
            "New Ticket Assigned",
            $"Ticket '{assignedEvent.TicketTitle}' has been automatically assigned to you.",
            cancellationToken);

        _logger.LogInformation(
            "Assignment notification sent. TicketId: {TicketId}, AgentId: {AgentId}",
            assignedEvent.TicketId,
            assignedEvent.AgentId);
    }
}
