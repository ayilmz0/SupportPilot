using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SupportPilot.Application.Features.Users.ManageAgentDepartments;

namespace SupportPilot.WebAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public sealed class AgentDepartmentsController : ControllerBase
{
    private readonly AssignAgentDepartmentService _assignService;
    private readonly RemoveAgentDepartmentService _removeService;
    private readonly GetAgentDepartmentsService _getService;

    public AgentDepartmentsController(
        AssignAgentDepartmentService assignService,
        RemoveAgentDepartmentService removeService,
        GetAgentDepartmentsService getService)
    {
        _assignService = assignService;
        _removeService = removeService;
        _getService = getService;
    }

    [HttpPost]
    public async Task<IActionResult> Assign(
        [FromBody] AssignAgentDepartmentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _assignService.ExecuteAsync(
            request,
            cancellationToken);

        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new
        {
            message = "Agent assigned to department successfully."
        });
    }

    [HttpDelete("{agentId:guid}/{departmentId:guid}")]
    public async Task<IActionResult> Remove(
        Guid agentId,
        Guid departmentId,
        CancellationToken cancellationToken)
    {
        var request = new RemoveAgentDepartmentRequest(
            agentId,
            departmentId);

        var result = await _removeService.ExecuteAsync(
            request,
            cancellationToken);

        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(new
        {
            message = "Agent removed from department successfully."
        });
    }

    [HttpGet("{agentId:guid}")]
    public async Task<IActionResult> GetAgentDepartments(
        Guid agentId,
        CancellationToken cancellationToken)
    {
        var result = await _getService.ExecuteAsync(
            agentId,
            cancellationToken);

        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return Ok(result.Value);
    }
}
