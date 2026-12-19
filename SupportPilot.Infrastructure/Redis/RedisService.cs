using StackExchange.Redis;
using SupportPilot.Application.Common.Interfaces;

namespace SupportPilot.Infrastructure.Redis;

public sealed class RedisService : IRedisService
{
    private readonly RedisConnection _redisConnection;

    public RedisService(RedisConnection redisConnection)
    {
        _redisConnection = redisConnection;
    }

    public async Task SetAsync(
        string key,
        string value,
        TimeSpan expiration,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await _redisConnection.Database.StringSetAsync(
            key,
            value,
            expiration)
            .WaitAsync(cancellationToken);
    }

    public async Task<string?> GetAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var value = await _redisConnection.Database
            .StringGetAsync(key)
            .WaitAsync(cancellationToken);

        return value.IsNull ? null : value.ToString();
    }

    public async Task RemoveAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await _redisConnection.Database
            .KeyDeleteAsync(key)
            .WaitAsync(cancellationToken);
    }

    public async Task<bool> ExistsAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return await _redisConnection.Database
            .KeyExistsAsync(key)
            .WaitAsync(cancellationToken);
    }

    public async Task<bool> SetIfNotExistsAsync(
        string key,
        string value,
        TimeSpan expiration,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return await _redisConnection.Database.StringSetAsync(
            key,
            value,
            expiration,
            When.NotExists)
            .WaitAsync(cancellationToken);
    }

    public async Task<bool> RemoveIfValueMatchesAsync(
    string key,
    string expectedValue,
    CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string script = """
        if redis.call('GET', KEYS[1]) == ARGV[1] then
            return redis.call('DEL', KEYS[1])
        end

        return 0
        """;

        var result = await _redisConnection.Database
            .ScriptEvaluateAsync(
                script,
                new RedisKey[] { key },
                new RedisValue[] { expectedValue })
            .WaitAsync(cancellationToken);

        return (int)result == 1;
    }

    public async Task<bool> CompleteIfValueMatchesAsync(
    string key,
    string expectedValue,
    TimeSpan expiration,
    CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string script = """
        if redis.call('GET', KEYS[1]) == ARGV[1] then
            redis.call('SET', KEYS[1], 'completed', 'EX', ARGV[2])
            return 1
        end

        return 0
        """;

        var expirationSeconds = (long)Math.Ceiling(
            expiration.TotalSeconds);

        if (expirationSeconds <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(expiration),
                "Expiration must be greater than zero.");
        }

        var result = await _redisConnection.Database
            .ScriptEvaluateAsync(
                script,
                new RedisKey[] { key },
                new RedisValue[]
                {
                expectedValue,
                expirationSeconds
                })
            .WaitAsync(cancellationToken);

        return (int)result == 1;
    }
}
