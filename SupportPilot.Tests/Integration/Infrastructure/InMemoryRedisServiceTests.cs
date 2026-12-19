using SupportPilot.Tests.Integration.Infrastructure;

namespace SupportPilot.Tests.Infrastructure;

public sealed class InMemoryRedisServiceTests
{
    private readonly InMemoryRedisService _redisService = new();

    [Fact]
    public async Task RemoveIfValueMatchesAsync_WhenTokenMatches_ShouldRemoveKey()
    {
        // Arrange
        await _redisService.SetAsync(
            "test-lock",
            "worker-A",
            TimeSpan.FromMinutes(5));

        // Act
        var result = await _redisService.RemoveIfValueMatchesAsync(
            "test-lock",
            "worker-A");

        // Assert
        Assert.True(result);

        var value = await _redisService.GetAsync("test-lock");

        Assert.Null(value);
    }

    [Fact]
    public async Task RemoveIfValueMatchesAsync_WhenTokenDoesNotMatch_ShouldPreserveKey()
    {
        // Arrange
        await _redisService.SetAsync(
            "test-lock",
            "worker-A",
            TimeSpan.FromMinutes(5));

        // Act
        var result = await _redisService.RemoveIfValueMatchesAsync(
            "test-lock",
            "worker-B");

        // Assert
        Assert.False(result);

        var value = await _redisService.GetAsync("test-lock");

        Assert.Equal("worker-A", value);
    }

    [Fact]
    public async Task RemoveIfValueMatchesAsync_WhenKeyDoesNotExist_ShouldReturnFalse()
    {
        // Act
        var result = await _redisService.RemoveIfValueMatchesAsync(
            "missing-lock",
            "worker-A");

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task CompleteIfValueMatchesAsync_WhenTokenMatches_ShouldMarkAsCompleted()
    {
        // Arrange
        await _redisService.SetAsync(
            "test-lock",
            "worker-A",
            TimeSpan.FromMinutes(5));

        // Act
        var result = await _redisService.CompleteIfValueMatchesAsync(
            "test-lock",
            "worker-A",
            TimeSpan.FromDays(7));

        // Assert
        Assert.True(result);

        var value = await _redisService.GetAsync("test-lock");

        Assert.Equal("completed", value);
    }

    [Fact]
    public async Task CompleteIfValueMatchesAsync_WhenTokenDoesNotMatch_ShouldPreserveLock()
    {
        // Arrange
        await _redisService.SetAsync(
            "test-lock",
            "worker-A",
            TimeSpan.FromMinutes(5));

        // Act
        var result = await _redisService.CompleteIfValueMatchesAsync(
            "test-lock",
            "worker-B",
            TimeSpan.FromDays(7));

        // Assert
        Assert.False(result);

        var value = await _redisService.GetAsync("test-lock");

        Assert.Equal("worker-A", value);
    }

    [Fact]
    public async Task CompleteIfValueMatchesAsync_WhenKeyDoesNotExist_ShouldReturnFalse()
    {
        // Act
        var result = await _redisService.CompleteIfValueMatchesAsync(
            "missing-lock",
            "worker-A",
            TimeSpan.FromDays(7));

        // Assert
        Assert.False(result);
    }
}
