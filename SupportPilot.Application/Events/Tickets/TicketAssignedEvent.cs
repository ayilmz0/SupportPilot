namespace SupportPilot.Application.Events.Tickets;

public sealed record TicketAssignedEvent(
    Guid TicketId,
    Guid AgentId,
    Guid DepartmentId,
    string TicketTitle,
    DateTime AssignedAtUtc
);