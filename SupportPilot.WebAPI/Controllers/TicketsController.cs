using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SupportPilot.Application.Features.Tickets.AnalyzeTicket;
using SupportPilot.Application.Features.Tickets.AssignTicket;
using SupportPilot.Application.Features.Tickets.CreateTicket;
using SupportPilot.Application.Features.Tickets.GetAllTickets;
using SupportPilot.Application.Features.Tickets.GetTicketById;
using SupportPilot.Application.Features.Tickets.UpdateTicket;
using SupportPilot.Application.Features.Tickets.UpdateTicketStatus;
using SupportPilot.Core.Enums;
using SupportPilot.WebAPI.Services;
using System.Security.Claims;

namespace SupportPilot.WebAPI.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class TicketsController : ControllerBase
{
    private readonly CreateTicketService _createTicketService;
    private readonly GetTicketByIdService _getTicketByIdService;
    private readonly GetAllTicketsService _getAllTicketsService;
    private readonly AssignTicketService _assignTicketService;
    private readonly UpdateTicketStatusService _updateTicketStatusService;
    private readonly AnalyzeTicketService _analyzeTicketService;
    private readonly UpdateTicketService _updateTicketService;
    private readonly IRealtimeNotificationService _notificationService;
    private readonly ILogger<TicketsController> _logger;

    public TicketsController(
        CreateTicketService createTicketService,
        GetTicketByIdService getTicketByIdService,
        GetAllTicketsService getAllTicketsService,
        AssignTicketService assignTicketService,
        UpdateTicketStatusService updateTicketStatusService,
        AnalyzeTicketService analyzeTicketService,
        UpdateTicketService updateTicketService,
        IRealtimeNotificationService notificationService,
        ILogger<TicketsController> logger)
    {
        _createTicketService = createTicketService;
        _getTicketByIdService = getTicketByIdService;
        _getAllTicketsService = getAllTicketsService;
        _assignTicketService = assignTicketService;
        _updateTicketStatusService = updateTicketStatusService;
        _analyzeTicketService = analyzeTicketService;
        _updateTicketService = updateTicketService;
        _notificationService = notificationService;
        _logger = logger;
    }

    [Authorize(Roles = "Customer")]
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateTicketRequest request,
        CancellationToken cancellationToken)
    {
        var userIdValue = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(userIdValue, out var customerId))
        {
            return Unauthorized(new
            {
                error = "Invalid user identity."
            });
        }

        var result = await _createTicketService.ExecuteAsync(
            customerId,
            request,
            cancellationToken);

        if (result.IsFailure)
        {
            return BadRequest(new
            {
                error = result.Error
            });
        }

        await SendNotificationSafelyAsync(
            () => _notificationService.SendToRoleAsync(
                "SupportAgent",
                "New Ticket Created",
                $"A new support ticket has been created. Ticket ID: {result.Value}",
                cancellationToken),
            "New Ticket Created");

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value },
            new { id = result.Value });
    }

    [Authorize(Roles = "Customer")]
    [HttpPut("{ticketId:guid}")]
    public async Task<IActionResult> Update(
        Guid ticketId,
        [FromBody] UpdateTicketRequest request,
        CancellationToken cancellationToken)
    {
        var customerIdValue = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(customerIdValue, out var customerId))
        {
            return Unauthorized(new
            {
                error = "Invalid user identity."
            });
        }

        var result = await _updateTicketService.ExecuteAsync(
            ticketId,
            customerId,
            request,
            cancellationToken);

        if (result.IsFailure)
        {
            return BadRequest(new
            {
                error = result.Error
            });
        }

        return Ok(new
        {
            message = "Ticket updated successfully."
        });
    }

    [Authorize]
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var userIdValue = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        var roleValue = User.FindFirstValue(
            ClaimTypes.Role);

        if (!Guid.TryParse(userIdValue, out var userId))
        {
            return Unauthorized(new
            {
                error = "Invalid user identity."
            });
        }

        if (!Enum.TryParse<UserRole>(
            roleValue,
            out var userRole))
        {
            return Unauthorized(new
            {
                error = "Invalid user role."
            });
        }

        var result = await _getTicketByIdService.ExecuteAsync(
            id,
            userId,
            userRole,
            cancellationToken);

        if (result.IsFailure)
        {
            return NotFound(new
            {
                error = result.Error
            });
        }

        return Ok(result.Value);
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] TicketStatus? status = null,
        [FromQuery] TicketPriority? priority = null,
        [FromQuery] TicketCategory? category = null,
        [FromQuery] string? searchTerm = null,
        [FromQuery] bool? requiresHumanReview = null,
        CancellationToken cancellationToken = default)
    {
        var userIdValue = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        var roleValue = User.FindFirstValue(
            ClaimTypes.Role);

        if (!Guid.TryParse(userIdValue, out var userId))
        {
            return Unauthorized(new
            {
                error = "Invalid user identity."
            });
        }

        if (!Enum.TryParse<UserRole>(
            roleValue,
            out var userRole))
        {
            return Unauthorized(new
            {
                error = "Invalid user role."
            });
        }

        var result = await _getAllTicketsService.ExecuteAsync(
         page,
         pageSize,
         status,
         priority,
         category,
         searchTerm,
         userId,
         userRole,
         cancellationToken,
         requiresHumanReview);

        if (result.IsFailure)
        {
            return BadRequest(new
            {
                error = result.Error
            });
        }

        return Ok(result.Value);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("{ticketId:guid}/assign")]
    public async Task<IActionResult> Assign(
        Guid ticketId,
        [FromBody] AssignTicketRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _assignTicketService.ExecuteAsync(
            ticketId,
            request.AgentId,
            request.DepartmentId,
            cancellationToken);

        if (result.IsFailure)
        {
            return BadRequest(new
            {
                error = result.Error
            });
        }

        await SendNotificationSafelyAsync(
            () => _notificationService.SendToUserAsync(
                request.AgentId.ToString(),
                "New Ticket Assigned",
                $"A new ticket has been assigned to you. Ticket ID: {ticketId}",
                cancellationToken),
            "New Ticket Assigned");

        return Ok(new
        {
            message = "Ticket assigned successfully."
        });
    }

    [Authorize(Roles = "SupportAgent")]
    [HttpPut("{ticketId:guid}/status")]
    public async Task<IActionResult> UpdateStatus(
        Guid ticketId,
        [FromBody] UpdateTicketStatusRequest request,
        CancellationToken cancellationToken)
    {
        var agentIdValue = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(agentIdValue, out var agentId))
        {
            return Unauthorized(new
            {
                error = "Invalid user identity."
            });
        }

        var ticketResult = await _getTicketByIdService.ExecuteAsync(
            ticketId,
            agentId,
            UserRole.SupportAgent,
            cancellationToken);

        if (ticketResult.IsFailure)
        {
            return NotFound(new
            {
                error = ticketResult.Error
            });
        }

        var ticket = ticketResult.Value;

        if (ticket is null)
        {
            return NotFound(new
            {
                error = "Ticket not found."
            });
        }

        var customerId = ticket.CustomerId;

        var result = await _updateTicketStatusService.ExecuteAsync(
            ticketId,
            agentId,
            request.Status,
            cancellationToken);

        if (result.IsFailure)
        {
            return BadRequest(new
            {
                error = result.Error
            });
        }

        await SendNotificationSafelyAsync(
            () => _notificationService.SendToUserAsync(
                customerId.ToString(),
                "Ticket Status Updated",
                $"Your ticket status has been changed to {request.Status}. Ticket ID: {ticketId}",
                cancellationToken),
            "Ticket Status Updated");

        return Ok(new
        {
            message = "Ticket status updated successfully."
        });
    }


    [Authorize(Roles = "SupportAgent")]
    [HttpPut("{ticketId:guid}/analyze")]
    public async Task<IActionResult> Analyze(
        Guid ticketId,
        [FromBody] AnalyzeTicketRequest request,
        CancellationToken cancellationToken)
    {
        var agentIdValue = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(agentIdValue, out var agentId))
        {
            return Unauthorized(new
            {
                error = "Invalid user identity."
            });
        }

        var result = await _analyzeTicketService.ExecuteAsync(
            ticketId,
            agentId,
            request.Category,
            request.Priority,
            cancellationToken);

        if (result.IsFailure)
        {
            return BadRequest(new
            {
                error = result.Error
            });
        }

        return Ok(new
        {
            message = "Ticket analyzed successfully."
        });
    }

    private async Task SendNotificationSafelyAsync(
        Func<Task> sendNotification,
        string notificationType)
    {
        try
        {
            await sendNotification();
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Failed to send {NotificationType} notification. " +
                "The ticket operation was completed successfully.",
                notificationType);
        }
    }
}
