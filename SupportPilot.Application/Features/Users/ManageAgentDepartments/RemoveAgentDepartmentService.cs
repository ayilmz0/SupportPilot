using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Application.Common.Results;

namespace SupportPilot.Application.Features.Users.ManageAgentDepartments;

public sealed class RemoveAgentDepartmentService
{
    private readonly IAgentDepartmentRepository _agentDepartmentRepository;

    public RemoveAgentDepartmentService(
        IAgentDepartmentRepository agentDepartmentRepository)
    {
        _agentDepartmentRepository = agentDepartmentRepository;
    }

    public async Task<Result> ExecuteAsync(
        RemoveAgentDepartmentRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (request.AgentId == Guid.Empty)
            return Result.Failure("Agent ID cannot be empty.");

        if (request.DepartmentId == Guid.Empty)
            return Result.Failure("Department ID cannot be empty.");

        await _agentDepartmentRepository.RemoveAsync(
            request.AgentId,
            request.DepartmentId,
            cancellationToken);

        return Result.Success();
    }
}
