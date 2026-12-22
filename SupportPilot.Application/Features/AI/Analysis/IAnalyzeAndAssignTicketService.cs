namespace SupportPilot.Application.Features.AI.Analysis;

public interface IAnalyzeAndAssignTicketService
{
    Task<TicketAutoAssignmentOutcome> ExecuteAsync(
        Guid ticketId,
        double minimumConfidence,
        CancellationToken cancellationToken = default);
}