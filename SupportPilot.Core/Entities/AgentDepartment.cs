namespace SupportPilot.Core.Entities;

public class AgentDepartment
{
    public Guid UserId { get; private set; }

    public Guid DepartmentId { get; private set; }

    public User User { get; private set; } = null!;

    public Department Department { get; private set; } = null!;

    private AgentDepartment()
    {
        // EF Core için.
    }

    public AgentDepartment(Guid userId, Guid departmentId)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("User ID cannot be empty.");

        if (departmentId == Guid.Empty)
            throw new ArgumentException("Department ID cannot be empty.");

        UserId = userId;
        DepartmentId = departmentId;
    }
}
