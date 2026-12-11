using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SupportPilot.Core.Entities;
using SupportPilot.Infrastructure.Data;
using SupportPilot.Infrastructure.Repositories;

namespace SupportPilot.Tests.Infrastructure.Repositories;

public sealed class RefreshTokenRepositoryTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private AppDbContext _context = null!;
    private RefreshTokenRepository _repository = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);

        await _context.Database.EnsureCreatedAsync();

        _repository = new RefreshTokenRepository(_context);
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
        await _connection.DisposeAsync();
    }

    private async Task<User> CreateUserAsync()
    {
        var user = new User(
            "Test",
            "User",
            $"test-{Guid.NewGuid()}@example.com");

        user.SetPasswordHash("hashed-password");

        await _context.Users.AddAsync(user);
        await _context.SaveChangesAsync();

        return user;
    }

    private static RefreshToken CreateRefreshToken(
        Guid userId,
        string tokenHash)
    {
        return new RefreshToken(
            userId,
            tokenHash,
            DateTime.UtcNow.AddDays(7));
    }

    [Fact]
    public async Task AddAsync_ValidToken_ShouldPersistToken()
    {
        // Arrange
        var user = await CreateUserAsync();

        var token = CreateRefreshToken(
            user.Id,
            "token-hash-1");

        // Act
        await _repository.AddAsync(token);

        // Assert
        var savedToken = await _context.RefreshTokens
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == token.Id);

        Assert.NotNull(savedToken);
        Assert.Equal(token.Id, savedToken.Id);
        Assert.Equal(user.Id, savedToken.UserId);
        Assert.Equal("token-hash-1", savedToken.TokenHash);
        Assert.Null(savedToken.RevokedAtUtc);
    }

    [Fact]
    public async Task GetByTokenHashAsync_ExistingHash_ShouldReturnToken()
    {
        // Arrange
        var user = await CreateUserAsync();

        var token = CreateRefreshToken(
            user.Id,
            "existing-token-hash");

        await _repository.AddAsync(token);

        // Act
        var result = await _repository.GetByTokenHashAsync(
            "existing-token-hash");

        // Assert
        Assert.NotNull(result);
        Assert.Equal(token.Id, result.Id);
        Assert.Equal(token.TokenHash, result.TokenHash);
    }

    [Fact]
    public async Task GetByTokenHashAsync_NonExistingHash_ShouldReturnNull()
    {
        // Arrange
        // Veritabanında bu hash bulunmuyor.

        // Act
        var result = await _repository.GetByTokenHashAsync(
            "unknown-token-hash");

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task RotateAsync_ValidTokens_ShouldRevokeOldAndSaveNewToken()
    {
        // Arrange
        var user = await CreateUserAsync();

        var currentToken = CreateRefreshToken(
            user.Id,
            "old-token-hash");

        await _repository.AddAsync(currentToken);

        var newToken = CreateRefreshToken(
            user.Id,
            "new-token-hash");

        // Act
        await _repository.RotateAsync(
            currentToken,
            newToken);

        // Assert
        var savedOldToken = await _context.RefreshTokens
            .AsNoTracking()
            .FirstAsync(x => x.Id == currentToken.Id);

        var savedNewToken = await _context.RefreshTokens
            .AsNoTracking()
            .FirstAsync(x => x.Id == newToken.Id);

        Assert.NotNull(savedOldToken.RevokedAtUtc);
        Assert.True(savedNewToken.IsActive);
        Assert.Equal("new-token-hash", savedNewToken.TokenHash);
    }

    [Fact]
    public async Task RevokeByTokenHashAsync_ExistingActiveToken_ShouldRevokeToken()
    {
        // Arrange
        var user = await CreateUserAsync();

        var token = CreateRefreshToken(
            user.Id,
            "active-token-hash");

        await _repository.AddAsync(token);

        // Act
        await _repository.RevokeByTokenHashAsync(
            "active-token-hash");

        // Assert
        var savedToken = await _context.RefreshTokens
            .AsNoTracking()
            .FirstAsync(x => x.Id == token.Id);

        Assert.NotNull(savedToken.RevokedAtUtc);
        Assert.False(savedToken.IsActive);
    }

    [Fact]
    public async Task RevokeByTokenHashAsync_NonExistingToken_ShouldNotThrow()
    {
        // Arrange
        // Veritabanında token bulunmuyor.

        // Act
        var exception = await Record.ExceptionAsync(
            () => _repository.RevokeByTokenHashAsync(
                "unknown-token-hash"));

        // Assert
        Assert.Null(exception);
    }

    [Fact]
    public async Task RevokeByTokenHashAsync_AlreadyRevokedToken_ShouldKeepRevocation()
    {
        // Arrange
        var user = await CreateUserAsync();

        var token = CreateRefreshToken(
            user.Id,
            "revoked-token-hash");

        token.Revoke();

        await _repository.AddAsync(token);

        var originalRevokedAt = token.RevokedAtUtc;

        // Act
        await _repository.RevokeByTokenHashAsync(
            "revoked-token-hash");

        // Assert
        var savedToken = await _context.RefreshTokens
            .AsNoTracking()
            .FirstAsync(x => x.Id == token.Id);

        Assert.Equal(
            originalRevokedAt,
            savedToken.RevokedAtUtc);
    }

    [Fact]
    public async Task RotateAsync_ShouldPersistBothTokenChanges()
    {
        // Arrange
        var user = await CreateUserAsync();

        var currentToken = CreateRefreshToken(
            user.Id,
            "rotation-old-hash");

        await _repository.AddAsync(currentToken);

        var newToken = CreateRefreshToken(
            user.Id,
            "rotation-new-hash");

        // Act
        await _repository.RotateAsync(
            currentToken,
            newToken);

        // Assert
        var tokenCount = await _context.RefreshTokens.CountAsync();

        Assert.Equal(2, tokenCount);

        var activeTokens = await _context.RefreshTokens
            .CountAsync(x => x.RevokedAtUtc == null);

        Assert.Equal(1, activeTokens);
    }


    [Fact]
    public async Task RotateAsync_WhenNewTokenInsertFails_ShouldRollbackOldTokenRevocation()
    {
        // Arrange
        var user = await CreateUserAsync();

        var currentToken = CreateRefreshToken(
            user.Id,
            "rollback-old-hash");

        await _repository.AddAsync(currentToken);

        var invalidNewToken = CreateRefreshToken(
            Guid.NewGuid(),
            "rollback-new-hash");

        // Act
        await Assert.ThrowsAsync<DbUpdateException>(
            () => _repository.RotateAsync(
                currentToken,
                invalidNewToken));

        // Assert
        var savedOldToken = await _context.RefreshTokens
            .AsNoTracking()
            .FirstAsync(x => x.Id == currentToken.Id);

        var newTokenExists = await _context.RefreshTokens
            .AnyAsync(x => x.TokenHash == "rollback-new-hash");

        Assert.Null(savedOldToken.RevokedAtUtc);
        Assert.False(newTokenExists);
    }


    [Fact]
    public async Task GetByTokenHashAsync_RevokedToken_ShouldStillReturnToken()
    {
        // Arrange
        var user = await CreateUserAsync();

        var token = CreateRefreshToken(
            user.Id,
            "revoked-lookup-hash");

        token.Revoke();

        await _repository.AddAsync(token);

        // Act
        var result = await _repository.GetByTokenHashAsync(
            "revoked-lookup-hash");

        // Assert
        Assert.NotNull(result);
        Assert.Equal(token.Id, result.Id);
        Assert.False(result.IsActive);
    }

    [Fact]
    public async Task RevokeByTokenHashAsync_ExpiredToken_ShouldNotRevokeAgain()
    {
        // Arrange
        var user = await CreateUserAsync();

        var token = CreateRefreshToken(
            user.Id,
            "expired-token-hash");

        await _repository.AddAsync(token);

        var expiredDate = DateTime.UtcNow.AddDays(-1);

        await _context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE RefreshTokens SET ExpiresAtUtc = {expiredDate} WHERE Id = {token.Id}");

        _context.ChangeTracker.Clear();

        // Act
        await _repository.RevokeByTokenHashAsync(
            "expired-token-hash");

        // Assert
        var savedToken = await _context.RefreshTokens
            .AsNoTracking()
            .FirstAsync(x => x.Id == token.Id);

        Assert.Null(savedToken.RevokedAtUtc);
        Assert.False(savedToken.IsActive);
    }

    [Fact]
    public async Task AddAsync_CancelledToken_ShouldThrowOperationCanceledException()
    {
        // Arrange
        var user = await CreateUserAsync();

        var token = CreateRefreshToken(
            user.Id,
            "cancelled-add-hash");

        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _repository.AddAsync(
                token,
                cancellationTokenSource.Token));

        var tokenExists = await _context.RefreshTokens
            .AsNoTracking()
            .AnyAsync(x => x.Id == token.Id);

        Assert.False(tokenExists);
    }

    [Fact]
    public async Task GetByTokenHashAsync_CancelledToken_ShouldThrowOperationCanceledException()
    {
        // Arrange
        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _repository.GetByTokenHashAsync(
                "cancelled-lookup-hash",
                cancellationTokenSource.Token));
    }

    [Fact]
    public async Task GetByTokenHashAsync_ShouldReturnTrackedEntity()
    {
        // Arrange
        var user = await CreateUserAsync();

        var token = CreateRefreshToken(
            user.Id,
            "tracked-token-hash");

        await _repository.AddAsync(token);

        _context.ChangeTracker.Clear();

        // Act
        var result = await _repository.GetByTokenHashAsync(
            "tracked-token-hash");

        // Assert
        Assert.NotNull(result);

        Assert.Equal(
            EntityState.Unchanged,
            _context.Entry(result).State);
    }

    [Fact]
    public async Task RotateAsync_CancelledToken_ShouldNotModifyExistingToken()
    {
        // Arrange
        var user = await CreateUserAsync();

        var currentToken = CreateRefreshToken(
            user.Id,
            "cancelled-rotation-old-hash");

        await _repository.AddAsync(currentToken);

        var newToken = CreateRefreshToken(
            user.Id,
            "cancelled-rotation-new-hash");

        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _repository.RotateAsync(
                currentToken,
                newToken,
                cancellationTokenSource.Token));

        // Assert
        _context.ChangeTracker.Clear();

        var savedOldToken = await _context.RefreshTokens
            .AsNoTracking()
            .FirstAsync(x => x.Id == currentToken.Id);

        var newTokenExists = await _context.RefreshTokens
            .AsNoTracking()
            .AnyAsync(x => x.Id == newToken.Id);

        Assert.True(savedOldToken.IsActive);
        Assert.Null(savedOldToken.RevokedAtUtc);
        Assert.False(newTokenExists);
    }

    [Fact]
    public async Task RevokeByTokenHashAsync_CancelledToken_ShouldThrowOperationCanceledException()
    {
        // Arrange
        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _repository.RevokeByTokenHashAsync(
                "cancelled-revoke-hash",
                cancellationTokenSource.Token));
    }
}
