namespace SupportPilot.Application.Features.Departments.Create;

public sealed record CreateDepartmentRequest(
    string Name,
    string Description);