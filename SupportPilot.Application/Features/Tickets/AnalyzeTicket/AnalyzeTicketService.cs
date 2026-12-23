using SupportPilot.Application.Abstractions.Persistence;
using SupportPilot.Application.Common.Results;
using SupportPilot.Core.Enums;

namespace SupportPilot.Application.Features.Tickets.AnalyzeTicket;

public sealed class AnalyzeTicketService
{
    private readonly ITicketRepository _ticketRepository;

    public AnalyzeTicketService(
        ITicketRepository ticketRepository)
    {
        _ticketRepository = ticketRepository;
    }

    public async Task<Result> ExecuteAsync(
        Guid ticketId,
        Guid agentId,
        TicketCategory category,
        TicketPriority priority,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (ticketId == Guid.Empty)
            return Result.Failure("Invalid ticket ID.");

        if (agentId == Guid.Empty)
            return Result.Failure("Invalid agent ID.");

        if (!Enum.IsDefined(typeof(TicketCategory), category))
            return Result.Failure("Invalid ticket category.");

        if (!Enum.IsDefined(typeof(TicketPriority), priority))
            return Result.Failure("Invalid ticket priority.");

        var ticket = await _ticketRepository.GetByIdForUpdateAsync(
            ticketId,
            cancellationToken);

        if (ticket is null)
            return Result.Failure("Ticket not found.");

        if (ticket.AssignedAgentId != agentId)
        {
            return Result.Failure(
                "You can only analyze tickets assigned to you.");
        }

        if (ticket.Status != TicketStatus.Pending &&
            ticket.Status != TicketStatus.Analyzing)
        {
            return Result.Failure(
                "Only pending or analyzing tickets can be analyzed.");
        }

        if (ticket.DepartmentId is not Guid departmentId ||
            departmentId == Guid.Empty)
        {
            return Result.Failure(
                "Ticket has no department assigned.");
        }

        ticket.ApplyAnalysis(
            category,
            priority,
            departmentId);

        await _ticketRepository.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
