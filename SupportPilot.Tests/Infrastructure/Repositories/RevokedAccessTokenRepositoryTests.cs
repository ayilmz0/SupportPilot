using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SupportPilot.Infrastructure.Data;
using SupportPilot.Infrastructure.Data.Repositories;

namespace SupportPilot.Tests.Infrastructure.Repositories;

public sealed class RevokedAccessTokenRepositoryTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private AppDbContext _context = null!;
    private RevokedAccessTokenRepository _repository = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);

        await _context.Database.EnsureCreatedAsync();

        _repository = new RevokedAccessTokenRepository(_context);
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task AddAsync_NewToken_ShouldPersistRevokedToken()
    {
        // Arrange
        const string tokenId = "jwt-token-001";
        var expiresAtUtc = DateTime.UtcNow.AddMinutes(15);

        // Act
        await _repository.AddAsync(tokenId, expiresAtUtc);

        // Assert
        var savedToken = await _context.RevokedAccessTokens
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.TokenId == tokenId);

        Assert.NotNull(savedToken);
        Assert.Equal(tokenId, savedToken.TokenId);
        Assert.Equal(expiresAtUtc, savedToken.ExpiresAtUtc);
        Assert.NotEqual(Guid.Empty, savedToken.Id);
    }

    [Fact]
    public async Task AddAsync_ExistingToken_ShouldNotCreateDuplicate()
    {
        // Arrange
        const string tokenId = "jwt-token-duplicate";
        var expiresAtUtc = DateTime.UtcNow.AddMinutes(15);

        await _repository.AddAsync(tokenId, expiresAtUtc);

        // Act
        await _repository.AddAsync(
            tokenId,
            expiresAtUtc.AddMinutes(5));

        // Assert
        var count = await _context.RevokedAccessTokens
            .CountAsync(x => x.TokenId == tokenId);

        Assert.Equal(1, count);
    }

    [Fact]
    public async Task ExistsAsync_ExistingToken_ShouldReturnTrue()
    {
        // Arrange
        const string tokenId = "jwt-token-exists";

        await _repository.AddAsync(
            tokenId,
            DateTime.UtcNow.AddMinutes(15));

        // Act
        var result = await _repository.ExistsAsync(tokenId);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public async Task ExistsAsync_NonExistingToken_ShouldReturnFalse()
    {
        // Arrange
        const string tokenId = "unknown-token";

        // Act
        var result = await _repository.ExistsAsync(tokenId);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task DeleteExpiredAsync_ExpiredTokens_ShouldDeleteOnlyExpiredRecords()
    {
        // Arrange
        var utcNow = DateTime.UtcNow;

        await _repository.AddAsync(
            "expired-token-1",
            utcNow.AddMinutes(-10));

        await _repository.AddAsync(
            "expired-token-2",
            utcNow.AddMinutes(-5));

        await _repository.AddAsync(
            "active-token",
            utcNow.AddMinutes(15));

        // Act
        var deletedCount = await _repository.DeleteExpiredAsync(utcNow);

        // Assert
        Assert.Equal(2, deletedCount);

        Assert.False(await _repository.ExistsAsync("expired-token-1"));
        Assert.False(await _repository.ExistsAsync("expired-token-2"));
        Assert.True(await _repository.ExistsAsync("active-token"));
    }

    [Fact]
    public async Task DeleteExpiredAsync_NoExpiredTokens_ShouldReturnZero()
    {
        // Arrange
        var utcNow = DateTime.UtcNow;

        await _repository.AddAsync(
            "active-token-1",
            utcNow.AddMinutes(10));

        await _repository.AddAsync(
            "active-token-2",
            utcNow.AddMinutes(20));

        // Act
        var deletedCount = await _repository.DeleteExpiredAsync(utcNow);

        // Assert
        Assert.Equal(0, deletedCount);
    }

    [Fact]
    public async Task DeleteExpiredAsync_ExpirationEqualsUtcNow_ShouldDeleteToken()
    {
        // Arrange
        var utcNow = DateTime.UtcNow;

        await _repository.AddAsync(
            "boundary-token",
            utcNow);

        // Act
        var deletedCount = await _repository.DeleteExpiredAsync(utcNow);

        // Assert
        Assert.Equal(1, deletedCount);
        Assert.False(await _repository.ExistsAsync("boundary-token"));
    }

    [Fact]
    public async Task AddAsync_ExistingToken_ShouldPreserveOriginalExpiration()
    {
        // Arrange
        const string tokenId = "jwt-token-preserve-expiration";

        var originalExpiration = DateTime.UtcNow.AddMinutes(15);
        var newExpiration = DateTime.UtcNow.AddMinutes(30);

        await _repository.AddAsync(tokenId, originalExpiration);

        // Act
        await _repository.AddAsync(tokenId, newExpiration);

        // Assert
        var savedToken = await _context.RevokedAccessTokens
            .AsNoTracking()
            .SingleAsync(x => x.TokenId == tokenId);

        Assert.Equal(originalExpiration, savedToken.ExpiresAtUtc);
    }

    [Fact]
    public async Task ExistsAsync_MultipleTokens_ShouldFindCorrectToken()
    {
        // Arrange
        await _repository.AddAsync(
            "jwt-token-a",
            DateTime.UtcNow.AddMinutes(10));

        await _repository.AddAsync(
            "jwt-token-b",
            DateTime.UtcNow.AddMinutes(20));

        await _repository.AddAsync(
            "jwt-token-c",
            DateTime.UtcNow.AddMinutes(30));

        // Act
        var result = await _repository.ExistsAsync("jwt-token-b");

        // Assert
        Assert.True(result);
        Assert.False(await _repository.ExistsAsync("jwt-token-d"));
    }

    [Fact]
    public async Task DeleteExpiredAsync_AllTokensExpired_ShouldDeleteAllRecords()
    {
        // Arrange
        var utcNow = DateTime.UtcNow;

        await _repository.AddAsync(
            "expired-token-a",
            utcNow.AddMinutes(-10));

        await _repository.AddAsync(
            "expired-token-b",
            utcNow.AddMinutes(-5));

        // Act
        var deletedCount = await _repository.DeleteExpiredAsync(utcNow);

        // Assert
        Assert.Equal(2, deletedCount);

        var remainingCount = await _context.RevokedAccessTokens.CountAsync();

        Assert.Equal(0, remainingCount);
    }

    [Fact]
    public async Task DeleteExpiredAsync_EmptyDatabase_ShouldReturnZero()
    {
        // Arrange
        var utcNow = DateTime.UtcNow;

        // Act
        var deletedCount = await _repository.DeleteExpiredAsync(utcNow);

        // Assert
        Assert.Equal(0, deletedCount);
    }

    [Fact]
    public async Task AddAsync_CancelledToken_ShouldThrowOperationCanceledException()
    {
        // Arrange
        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _repository.AddAsync(
                "cancelled-token",
                DateTime.UtcNow.AddMinutes(15),
                cancellationTokenSource.Token));
    }

    [Fact]
    public async Task ExistsAsync_CancelledToken_ShouldThrowOperationCanceledException()
    {
        // Arrange
        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _repository.ExistsAsync(
                "cancelled-token",
                cancellationTokenSource.Token));
    }

    [Fact]
    public async Task DeleteExpiredAsync_CancelledToken_ShouldThrowOperationCanceledException()
    {
        // Arrange
        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _repository.DeleteExpiredAsync(
                DateTime.UtcNow,
                cancellationTokenSource.Token));
    }
}
