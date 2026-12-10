using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SupportPilot.Core.Entities;
using SupportPilot.Core.Enums;
using SupportPilot.Infrastructure.Data;
using SupportPilot.Infrastructure.Data.Repositories;

namespace SupportPilot.Tests.Infrastructure.Repositories;

public sealed class UserRepositoryTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private AppDbContext _context = null!;
    private UserRepository _repository = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);

        await _context.Database.EnsureCreatedAsync();

        _repository = new UserRepository(_context);
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
        await _connection.DisposeAsync();
    }

    private static User CreateUser(
        string email = "test@example.com")
    {
        var user = new User(
            "Test",
            "User",
            email);

        user.SetPasswordHash("hashed-password");

        return user;
    }

    [Fact]
    public async Task ExistsByEmailAsync_ExistingEmail_ShouldReturnTrue()
    {
        // Arrange
        var user = CreateUser();

        await _context.Users.AddAsync(user);
        await _context.SaveChangesAsync();

        // Act
        var result = await _repository.ExistsByEmailAsync(
            "test@example.com");

        // Assert
        Assert.True(result);
    }

    [Fact]
    public async Task ExistsByEmailAsync_NonExistingEmail_ShouldReturnFalse()
    {
        // Arrange
        // Veritabanında kullanıcı bulunmuyor.

        // Act
        var result = await _repository.ExistsByEmailAsync(
            "unknown@example.com");

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task AddAsync_ValidUser_ShouldPersistUser()
    {
        // Arrange
        var user = CreateUser();

        // Act
        await _repository.AddAsync(user);

        // Assert
        var savedUser = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == user.Id);

        Assert.NotNull(savedUser);
        Assert.Equal(user.Id, savedUser.Id);
        Assert.Equal("test@example.com", savedUser.Email);
        Assert.Equal("hashed-password", savedUser.PasswordHash);
    }

    [Fact]
    public async Task GetByEmailAsync_ExistingEmail_ShouldReturnUser()
    {
        // Arrange
        var user = CreateUser();

        await _context.Users.AddAsync(user);
        await _context.SaveChangesAsync();

        // Act
        var result = await _repository.GetByEmailAsync(
            "test@example.com");

        // Assert
        Assert.NotNull(result);
        Assert.Equal(user.Id, result.Id);
        Assert.Equal(user.Email, result.Email);
    }

    [Fact]
    public async Task GetByEmailAsync_NonExistingEmail_ShouldReturnNull()
    {
        // Arrange
        // Veritabanında kullanıcı bulunmuyor.

        // Act
        var result = await _repository.GetByEmailAsync(
            "unknown@example.com");

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task GetByIdAsync_ExistingId_ShouldReturnUser()
    {
        // Arrange
        var user = CreateUser();

        await _context.Users.AddAsync(user);
        await _context.SaveChangesAsync();

        // Act
        var result = await _repository.GetByIdAsync(user.Id);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(user.Id, result.Id);
    }

    [Fact]
    public async Task GetByIdAsync_NonExistingId_ShouldReturnNull()
    {
        // Arrange
        var userId = Guid.NewGuid();

        // Act
        var result = await _repository.GetByIdAsync(userId);

        // Assert
        Assert.Null(result);
    }
}
