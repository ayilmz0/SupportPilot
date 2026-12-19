using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;

namespace SupportPilot.WebAPI.Hubs;

[Authorize]
public sealed class NotificationHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        var userId = Context.UserIdentifier;

        if (!string.IsNullOrWhiteSpace(userId))
        {
            await Groups.AddToGroupAsync(
                Context.ConnectionId,
                $"user:{userId}");
        }

        var role = Context.User?.FindFirst(
            ClaimTypes.Role)?.Value;

        if (!string.IsNullOrWhiteSpace(role))
        {
            await Groups.AddToGroupAsync(
                Context.ConnectionId,
                $"role:{role}");
        }

        await base.OnConnectedAsync();
    }
}
