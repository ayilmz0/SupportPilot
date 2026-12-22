namespace SupportPilot.Application.Common.Interfaces;

public interface IAgentDepartmentRepository
{
    Task AssignAsync(
        Guid userId,
        Guid departmentId,
        CancellationToken cancellationToken = default);

    Task RemoveAsync(
        Guid userId,
        Guid departmentId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetDepartmentIdsByAgentIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetAgentIdsByDepartmentIdAsync(
        Guid departmentId,
        CancellationToken cancellationToken = default);
}
