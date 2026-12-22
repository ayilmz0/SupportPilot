namespace SupportPilot.Application.Features.Users.ManageAgentDepartments;

public sealed record RemoveAgentDepartmentRequest(
    Guid AgentId,
    Guid DepartmentId);
