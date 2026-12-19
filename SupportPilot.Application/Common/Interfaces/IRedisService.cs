namespace SupportPilot.Application.Common.Interfaces;

public interface IRedisService
{
    Task SetAsync(
        string key,
        string value,
        TimeSpan expiration,
        CancellationToken cancellationToken = default);

    Task<string?> GetAsync(
        string key,
        CancellationToken cancellationToken = default);

    Task RemoveAsync(
        string key,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(
        string key,
        CancellationToken cancellationToken = default);

    Task<bool> SetIfNotExistsAsync(
        string key,
        string value,
        TimeSpan expiration,
        CancellationToken cancellationToken = default);

    Task<bool> RemoveIfValueMatchesAsync(
    string key,
    string expectedValue,
    CancellationToken cancellationToken = default);

    Task<bool> CompleteIfValueMatchesAsync(
    string key,
    string expectedValue,
    TimeSpan expiration,
    CancellationToken cancellationToken = default);
}
