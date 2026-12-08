namespace SupportPilot.Application.Features.Tickets.CreateTicket;

public sealed record CreateTicketRequest(
    string Title,
    string Description);
