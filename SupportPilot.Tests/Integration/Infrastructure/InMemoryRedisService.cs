using System.Collections.Concurrent;
using SupportPilot.Application.Common.Interfaces;

namespace SupportPilot.Tests.Integration.Infrastructure;

public sealed class InMemoryRedisService : IRedisService
{
    private readonly ConcurrentDictionary<string, RedisEntry> _store = new();

    public Task SetAsync(
        string key,
        string value,
        TimeSpan expiration,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _store[key] = new RedisEntry(
            value,
            DateTimeOffset.UtcNow.Add(expiration));

        return Task.CompletedTask;
    }

    public Task<string?> GetAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!_store.TryGetValue(key, out var entry))
            return Task.FromResult<string?>(null);

        if (entry.ExpiresAt <= DateTimeOffset.UtcNow)
        {
            _store.TryRemove(key, out _);
            return Task.FromResult<string?>(null);
        }

        return Task.FromResult<string?>(entry.Value);
    }

    public Task RemoveAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _store.TryRemove(key, out _);

        return Task.CompletedTask;
    }

    public async Task<bool> ExistsAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        var value = await GetAsync(key, cancellationToken);
        return value is not null;
    }

    private sealed record RedisEntry(
        string Value,
        DateTimeOffset ExpiresAt);
}
