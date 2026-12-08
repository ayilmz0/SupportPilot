using SupportPilot.Core.Enums;

namespace SupportPilot.Application.Features.Tickets.AnalyzeTicket;

public sealed record AnalyzeTicketRequest(
    TicketCategory Category,
    TicketPriority Priority);
