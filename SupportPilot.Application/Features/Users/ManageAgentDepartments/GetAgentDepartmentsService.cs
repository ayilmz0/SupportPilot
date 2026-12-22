
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Application.Common.Results;
using SupportPilot.Application.Features.Departments.Common;
namespace SupportPilot.Application.Features.Users.ManageAgentDepartments;

public sealed class GetAgentDepartmentsService
{
    private readonly IAgentDepartmentRepository _agentDepartmentRepository;
    private readonly IDepartmentRepository _departmentRepository;

    public GetAgentDepartmentsService(
        IAgentDepartmentRepository agentDepartmentRepository,
        IDepartmentRepository departmentRepository)
    {
        _agentDepartmentRepository = agentDepartmentRepository;
        _departmentRepository = departmentRepository;
    }

    public async Task<Result<IReadOnlyList<DepartmentDto>>> ExecuteAsync(
        Guid agentId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (agentId == Guid.Empty)
            return Result<IReadOnlyList<DepartmentDto>>.Failure(
                "Agent ID cannot be empty.");

        var departmentIds =
            await _agentDepartmentRepository.GetDepartmentIdsByAgentIdAsync(
                agentId,
                cancellationToken);

        var departments =
            await _departmentRepository.GetAllActiveAsync(
                cancellationToken);

        var assignedDepartments = departments
            .Where(department => departmentIds.Contains(department.Id))
            .Select(department => new DepartmentDto(
                department.Id,
                department.Name,
                department.Description,
                department.CreatedAtUtc))
            .ToList();

        return Result<IReadOnlyList<DepartmentDto>>.Success(
            assignedDepartments);
    }
}
