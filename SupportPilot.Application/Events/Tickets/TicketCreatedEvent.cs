namespace SupportPilot.Application.Events.Tickets;

public sealed record TicketCreatedEvent(
    Guid TicketId,
    Guid CustomerId,
    string Title,
    DateTime CreatedAtUtc
);
