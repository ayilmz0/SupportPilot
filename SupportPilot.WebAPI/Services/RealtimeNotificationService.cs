using Microsoft.AspNetCore.SignalR;
using SupportPilot.WebAPI.Hubs;

namespace SupportPilot.WebAPI.Services;

public sealed class RealtimeNotificationService
    : IRealtimeNotificationService
{
    private readonly IHubContext<NotificationHub> _hubContext;

    public RealtimeNotificationService(
        IHubContext<NotificationHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public Task SendToUserAsync(
        string userId,
        string title,
        string message,
        CancellationToken cancellationToken = default)
    {
        return _hubContext.Clients
            .Group($"user:{userId}")
            .SendAsync(
                "ReceiveNotification",
                new
                {
                    Title = title,
                    Message = message,
                    CreatedAtUtc = DateTime.UtcNow
                },
                cancellationToken);
    }

    public Task SendToRoleAsync(
        string role,
        string title,
        string message,
        CancellationToken cancellationToken = default)
    {
        return _hubContext.Clients
            .Group($"role:{role}")
            .SendAsync(
                "ReceiveNotification",
                new
                {
                    Title = title,
                    Message = message,
                    CreatedAtUtc = DateTime.UtcNow
                },
                cancellationToken);
    }
}
