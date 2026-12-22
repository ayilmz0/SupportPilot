using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Application.Common.Results;

namespace SupportPilot.Application.Features.Users.ManageAgentDepartments;

public sealed class AssignAgentDepartmentService
{
    private readonly IAgentDepartmentRepository _agentDepartmentRepository;

    public AssignAgentDepartmentService(
        IAgentDepartmentRepository agentDepartmentRepository)
    {
        _agentDepartmentRepository = agentDepartmentRepository;
    }

    public async Task<Result> ExecuteAsync(
        AssignAgentDepartmentRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (request.AgentId == Guid.Empty)
            return Result.Failure("Agent ID cannot be empty.");

        if (request.DepartmentId == Guid.Empty)
            return Result.Failure("Department ID cannot be empty.");

        try
        {
            await _agentDepartmentRepository.AssignAsync(
                request.AgentId,
                request.DepartmentId,
                cancellationToken);

            return Result.Success();
        }
        catch (InvalidOperationException exception)
        {
            return Result.Failure(exception.Message);
        }
    }
}
