using SupportPilot.Application.Abstractions.Persistence;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Application.Common.Results;

namespace SupportPilot.Application.Features.AI.Assignment;

public sealed class SelectAgentForDepartmentService
{
    private readonly IAgentDepartmentRepository _agentDepartmentRepository;
    private readonly ITicketRepository _ticketRepository;

    public SelectAgentForDepartmentService(
        IAgentDepartmentRepository agentDepartmentRepository,
        ITicketRepository ticketRepository)
    {
        _agentDepartmentRepository = agentDepartmentRepository;
        _ticketRepository = ticketRepository;
    }

    public async Task<Result<Guid>> ExecuteAsync(
        Guid departmentId,
        CancellationToken cancellationToken = default)
    {
        if (departmentId == Guid.Empty)
            return Result<Guid>.Failure("Department ID cannot be empty.");

        var agentIds =
            await _agentDepartmentRepository.GetAgentIdsByDepartmentIdAsync(
                departmentId,
                cancellationToken);

        if (agentIds.Count == 0)
        {
            return Result<Guid>.Failure(
                "No active support agents are assigned to this department.");
        }

        var ticketCounts =
            await _ticketRepository.GetActiveTicketCountsByAgentIdsAsync(
                agentIds,
                cancellationToken);

        var selectedAgentId = agentIds
            .OrderBy(agentId =>
                ticketCounts.TryGetValue(agentId, out var count)
                    ? count
                    : 0)
            .ThenBy(agentId => agentId)
            .First();

        return Result<Guid>.Success(selectedAgentId);
    }
}