using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Application.DTOs;

namespace SupportPilot.Application.Features.Users.GetAllActiveAgents;

public sealed class GetAllActiveAgentsService
{
    private readonly IUserRepository _userRepository;

    public GetAllActiveAgentsService(
        IUserRepository userRepository)
    {
        _userRepository = userRepository;
    }

    public async Task<IReadOnlyList<AgentDto>> ExecuteAsync(
        CancellationToken cancellationToken = default)
    {
        var agents = await _userRepository.GetAllActiveAgentsAsync(
            cancellationToken);

        return agents
            .Select(agent => new AgentDto(
                agent.Id,
                agent.FirstName,
                agent.LastName,
                agent.Email))
            .ToList();
    }
}
