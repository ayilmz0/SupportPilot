using Microsoft.EntityFrameworkCore;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Core.Entities;
using SupportPilot.Core.Enums;
using SupportPilot.Infrastructure.Data;

namespace SupportPilot.Infrastructure.Repositories;

public sealed class AgentDepartmentRepository
    : IAgentDepartmentRepository
{
    private readonly AppDbContext _context;

    public AgentDepartmentRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task AssignAsync(
        Guid userId,
        Guid departmentId,
        CancellationToken cancellationToken = default)
    {
        var agent = await _context.Users
            .FirstOrDefaultAsync(
                user => user.Id == userId &&
                        user.Role == UserRole.SupportAgent &&
                        user.IsActive,
                cancellationToken);

        if (agent is null)
            throw new InvalidOperationException(
                "Active support agent not found.");

        var department = await _context.Departments
            .FirstOrDefaultAsync(
                department => department.Id == departmentId &&
                              department.IsActive,
                cancellationToken);

        if (department is null)
            throw new InvalidOperationException(
                "Active department not found.");

        var alreadyAssigned = await _context.AgentDepartments
            .AnyAsync(
                x => x.UserId == userId &&
                     x.DepartmentId == departmentId,
                cancellationToken);

        if (alreadyAssigned)
            return;

        var assignment = new AgentDepartment(userId, departmentId);

        await _context.AgentDepartments.AddAsync(
            assignment,
            cancellationToken);

        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveAsync(
        Guid userId,
        Guid departmentId,
        CancellationToken cancellationToken = default)
    {
        var assignment = await _context.AgentDepartments
            .FirstOrDefaultAsync(
                x => x.UserId == userId &&
                     x.DepartmentId == departmentId,
                cancellationToken);

        if (assignment is null)
            return;

        _context.AgentDepartments.Remove(assignment);

        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> GetDepartmentIdsByAgentIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await _context.AgentDepartments
            .AsNoTracking()
            .Where(x => x.UserId == userId)
            .Select(x => x.DepartmentId)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> GetAgentIdsByDepartmentIdAsync(
        Guid departmentId,
        CancellationToken cancellationToken = default)
    {
        return await _context.AgentDepartments
            .AsNoTracking()
            .Where(x =>
                x.DepartmentId == departmentId &&
                x.User.IsActive &&
                x.User.Role == UserRole.SupportAgent)
            .Select(x => x.UserId)
            .ToListAsync(cancellationToken);
    }
}
