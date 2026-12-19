using System.Collections.Concurrent;
using SupportPilot.Application.Common.Interfaces;

namespace SupportPilot.Tests.Integration.Infrastructure;

public sealed class InMemoryRedisService : IRedisService
{
    private readonly ConcurrentDictionary<string, RedisEntry> _store = new();
    private readonly object _syncLock = new();

    public Task<bool> SetIfNotExistsAsync(
        string key,
        string value,
        TimeSpan expiration,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var entry = new RedisEntry(
            value,
            DateTimeOffset.UtcNow.Add(expiration));

        var added = _store.TryAdd(key, entry);

        return Task.FromResult(added);
    }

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

    public Task<bool> RemoveIfValueMatchesAsync(
    string key,
    string expectedValue,
    CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_syncLock)
        {
            if (!_store.TryGetValue(key, out var entry))
                return Task.FromResult(false);

            if (entry.ExpiresAt <= DateTimeOffset.UtcNow)
            {
                _store.TryRemove(key, out _);
                return Task.FromResult(false);
            }

            if (entry.Value != expectedValue)
                return Task.FromResult(false);

            _store.TryRemove(key, out _);

            return Task.FromResult(true);
        }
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

    public Task<bool> CompleteIfValueMatchesAsync(
    string key,
    string expectedValue,
    TimeSpan expiration,
    CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (expiration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(expiration));
        }

        lock (_syncLock)
        {
            if (!_store.TryGetValue(key, out var entry))
                return Task.FromResult(false);

            if (entry.ExpiresAt <= DateTimeOffset.UtcNow)
            {
                _store.TryRemove(key, out _);
                return Task.FromResult(false);
            }

            if (entry.Value != expectedValue)
                return Task.FromResult(false);

            _store[key] = new RedisEntry(
                "completed",
                DateTimeOffset.UtcNow.Add(expiration));

            return Task.FromResult(true);
        }
    }
}
