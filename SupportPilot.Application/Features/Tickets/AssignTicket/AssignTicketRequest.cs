namespace SupportPilot.Application.Features.Tickets.AssignTicket;

public sealed record AssignTicketRequest(
    Guid AgentId,
    Guid DepartmentId);
