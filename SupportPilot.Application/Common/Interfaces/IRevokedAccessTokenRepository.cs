namespace SupportPilot.Application.Common.Interfaces;

public interface IRevokedAccessTokenRepository
{
    Task AddAsync(
        string tokenId,
        DateTime expiresAtUtc,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(
        string tokenId,
        CancellationToken cancellationToken = default);

    Task<int> DeleteExpiredAsync(
        DateTime utcNow,
        CancellationToken cancellationToken = default);
}
