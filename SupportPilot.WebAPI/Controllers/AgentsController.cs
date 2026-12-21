using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SupportPilot.Application.Features.Users.GetAllActiveAgents;

namespace SupportPilot.WebAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public sealed class AgentsController : ControllerBase
{
    private readonly GetAllActiveAgentsService _agentService;

    public AgentsController(
        GetAllActiveAgentsService agentService)
    {
        _agentService = agentService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        CancellationToken cancellationToken)
    {
        var agents = await _agentService.ExecuteAsync(
            cancellationToken);

        return Ok(agents);
    }
}
