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

        var nameIdentifier = Context.User?
            .FindFirst(ClaimTypes.NameIdentifier)?.Value;

        var subject = Context.User?
            .FindFirst("sub")?.Value;

        var role = Context.User?
            .FindFirst(ClaimTypes.Role)?.Value;

        Console.WriteLine(
            $"SignalR UserIdentifier: {userId}");

        Console.WriteLine(
            $"SignalR NameIdentifier: {nameIdentifier}");

        Console.WriteLine(
            $"SignalR Subject: {subject}");

        Console.WriteLine(
            $"SignalR Role: {role}");

        if (!string.IsNullOrWhiteSpace(userId))
        {
            await Groups.AddToGroupAsync(
                Context.ConnectionId,
                $"user:{userId}");
        }

        if (!string.IsNullOrWhiteSpace(role))
        {
            await Groups.AddToGroupAsync(
                Context.ConnectionId,
                $"role:{role}");
        }

        await base.OnConnectedAsync();
    }
}