using SupportPilot.Application.Abstractions.Persistence;
using SupportPilot.Application.Common.Results;
using SupportPilot.Core.Enums;

namespace SupportPilot.Application.Features.Tickets.UpdateTicketStatus;

public sealed class UpdateTicketStatusService
{
    private readonly ITicketRepository _ticketRepository;

    public UpdateTicketStatusService(
        ITicketRepository ticketRepository)
    {
        _ticketRepository = ticketRepository;
    }

    public async Task<Result> ExecuteAsync(
        Guid ticketId,
        Guid agentId,
        TicketStatus newStatus,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (ticketId == Guid.Empty)
            return Result.Failure("Invalid ticket ID.");

        if (agentId == Guid.Empty)
            return Result.Failure("Invalid agent ID.");

        if (!Enum.IsDefined(typeof(TicketStatus), newStatus))
            return Result.Failure("Invalid ticket status.");

        var ticket = await _ticketRepository.GetByIdForUpdateAsync(
            ticketId,
            cancellationToken);

        if (ticket is null)
            return Result.Failure("Ticket not found.");

        if (ticket.AssignedAgentId != agentId)
            return Result.Failure(
                "You can only update tickets assigned to you.");

        try
        {
            switch (newStatus)
            {
                case TicketStatus.InProgress:
                    ticket.StartProgress();
                    break;

                case TicketStatus.Resolved:
                    ticket.Resolve();
                    break;

                default:
                    return Result.Failure(
                        "This status transition is not supported.");
            }
        }
        catch (InvalidOperationException exception)
        {
            return Result.Failure(exception.Message);
        }

        await _ticketRepository.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
