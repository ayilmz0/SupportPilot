using SupportPilot.Core.Enums;

namespace SupportPilot.Application.Features.Tickets.UpdateTicketStatus;

public sealed record UpdateTicketStatusRequest(
    TicketStatus Status);
