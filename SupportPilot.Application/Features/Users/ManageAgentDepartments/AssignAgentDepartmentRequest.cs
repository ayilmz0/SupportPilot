namespace SupportPilot.Application.Features.Users.ManageAgentDepartments;

public sealed record AssignAgentDepartmentRequest(
    Guid AgentId,
    Guid DepartmentId);
