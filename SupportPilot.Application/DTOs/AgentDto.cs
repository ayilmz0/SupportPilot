namespace SupportPilot.Application.DTOs;

public sealed record AgentDto(
    Guid Id,
    string FirstName,
    string LastName,
    string Email);
