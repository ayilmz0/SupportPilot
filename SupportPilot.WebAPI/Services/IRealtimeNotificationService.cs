namespace SupportPilot.WebAPI.Services;

public interface IRealtimeNotificationService
{
    Task SendToUserAsync(
        string userId,
        string title,
        string message,
        CancellationToken cancellationToken = default);

    Task SendToRoleAsync(
        string role,
        string title,
        string message,
        CancellationToken cancellationToken = default);
}
