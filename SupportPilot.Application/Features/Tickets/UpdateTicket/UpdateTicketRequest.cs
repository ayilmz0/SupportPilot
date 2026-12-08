namespace SupportPilot.Application.Features.Tickets.UpdateTicket;

public sealed record UpdateTicketRequest(
    string Title,
    string Description);
