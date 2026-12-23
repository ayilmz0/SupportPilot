using SupportPilot.Application.Abstractions.Persistence;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Application.Common.Interfaces.AI;
using SupportPilot.Application.Features.AI.Assignment;
using SupportPilot.Core.Enums;

namespace SupportPilot.Application.Features.AI.Analysis;

public sealed class AnalyzeAndAssignTicketService
    : IAnalyzeAndAssignTicketService
{
    private readonly ITicketRepository _ticketRepository;
    private readonly IDepartmentRepository _departmentRepository;
    private readonly IAiTicketAnalysisService _aiService;
    private readonly SelectAgentForDepartmentService _agentSelector;

    public AnalyzeAndAssignTicketService(
        ITicketRepository ticketRepository,
        IDepartmentRepository departmentRepository,
        IAiTicketAnalysisService aiService,
        SelectAgentForDepartmentService agentSelector)
    {
        _ticketRepository = ticketRepository;
        _departmentRepository = departmentRepository;
        _aiService = aiService;
        _agentSelector = agentSelector;
    }

    public async Task<TicketAutoAssignmentOutcome> ExecuteAsync(
        Guid ticketId,
        double minimumConfidence,
        CancellationToken cancellationToken = default)
    {
        if (ticketId == Guid.Empty)
            throw new ArgumentException(
                "Ticket ID cannot be empty.");

        if (minimumConfidence is < 0 or > 1)
            throw new ArgumentOutOfRangeException(
                nameof(minimumConfidence));

        var ticket = await _ticketRepository.GetByIdForUpdateAsync(
            ticketId,
            cancellationToken);

        if (ticket is null)
        {
            return new TicketAutoAssignmentOutcome(
                TicketAutoAssignmentStatus.Skipped,
                "Ticket was not found.");
        }

        if (ticket.Status != TicketStatus.Pending &&
            ticket.Status != TicketStatus.Analyzing)
        {
            return new TicketAutoAssignmentOutcome(
                TicketAutoAssignmentStatus.Skipped,
                "Ticket is not waiting for AI analysis.");
        }

        if (ticket.AssignedAgentId.HasValue ||
            ticket.DepartmentId.HasValue)
        {
            return new TicketAutoAssignmentOutcome(
                TicketAutoAssignmentStatus.Skipped,
                "Ticket is already assigned.");
        }

        var departments =
            await _departmentRepository.GetAllActiveAsync(
                cancellationToken);

        if (departments.Count == 0)
        {
            ticket.MarkAsRequiresHumanReview();

            await _ticketRepository.SaveChangesAsync(
                cancellationToken);

            return new TicketAutoAssignmentOutcome(
                TicketAutoAssignmentStatus.NeedsHumanReview,
                "No active departments are available.");
        }

        var departmentOptions = departments
            .Select(department => new AiDepartmentOption(
                department.Id,
                department.Name,
                department.Description))
            .ToArray();

        var analysis = await _aiService.AnalyzeAsync(
            ticket.Title,
            ticket.Description,
            departmentOptions,
            cancellationToken);

        if (analysis.Confidence < minimumConfidence)
        {
            ticket.MarkAsRequiresHumanReview();

            await _ticketRepository.SaveChangesAsync(
                cancellationToken);

            return new TicketAutoAssignmentOutcome(
                TicketAutoAssignmentStatus.NeedsHumanReview,
                "AI confidence is below the required threshold.",
                analysis.Confidence,
                analysis.DepartmentId);
        }

        ticket.ApplyAnalysis(
                analysis.Category,
                analysis.Priority,
                analysis.DepartmentId);

        var agentResult = await _agentSelector.ExecuteAsync(
            analysis.DepartmentId,
            cancellationToken);

        if (agentResult.IsFailure)
        {
            ticket.MarkAsRequiresHumanReview();

            await _ticketRepository.SaveChangesAsync(
                cancellationToken);

            return new TicketAutoAssignmentOutcome(
                TicketAutoAssignmentStatus.NeedsHumanReview,
                agentResult.Error ?? "No available agent was found.",
                analysis.Confidence,
                analysis.DepartmentId);
        }

        var agentId = agentResult.Value;

        ticket.AssignTo(
            agentId,
            analysis.DepartmentId);

        await _ticketRepository.SaveChangesAsync(
            cancellationToken);

        return new TicketAutoAssignmentOutcome(
            TicketAutoAssignmentStatus.Assigned,
            analysis.Reason,
            analysis.Confidence,
            analysis.DepartmentId,
            agentId);
    }
}
