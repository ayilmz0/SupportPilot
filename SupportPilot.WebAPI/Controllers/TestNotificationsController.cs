using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SupportPilot.WebAPI.Services;

namespace SupportPilot.WebAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class TestNotificationsController : ControllerBase
{
    private readonly IRealtimeNotificationService _notificationService;

    public TestNotificationsController(
        IRealtimeNotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    [HttpPost("me")]
    public async Task<IActionResult> SendToMe(
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirst(
            System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        await _notificationService.SendToUserAsync(
            userId,
            "SignalR Test",
            "Your real-time notification is working!",
            cancellationToken);

        return Ok(new
        {
            message = "Notification sent successfully."
        });
    }
}
