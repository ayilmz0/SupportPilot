using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Core.Entities;
using SupportPilot.Core.Enums;
using SupportPilot.Infrastructure.Data;
using SupportPilot.Infrastructure.Data.Seed;

namespace SupportPilot.Tests.Infrastructure.Seed;

public sealed class DevelopmentDataSeederTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private AppDbContext _context = null!;
    private IPasswordHasher _passwordHasher = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);

        await _context.Database.EnsureCreatedAsync();

        _passwordHasher = Substitute.For<IPasswordHasher>();

        _passwordHasher.Hash(Arg.Any<string>())
            .Returns("hashed-password");
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task SeedAsync_EmptyPassword_ShouldThrowInvalidOperationException()
    {
        // Arrange
        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => DevelopmentDataSeeder.SeedAsync(
                _context,
                _passwordHasher,
                ""));
    }

    [Fact]
    public async Task SeedAsync_PasswordExceeding72Utf8Bytes_ShouldThrowInvalidOperationException()
    {
        // Arrange
        var password = new string('é', 37);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => DevelopmentDataSeeder.SeedAsync(
                _context,
                _passwordHasher,
                password));

        _passwordHasher.DidNotReceive()
            .Hash(Arg.Any<string>());
    }

    [Fact]
    public async Task SeedAsync_EmptyDatabase_ShouldCreateDepartmentCustomerAndAdmin()
    {
        // Arrange
        const string adminPassword = "Development123!";

        // Act
        await DevelopmentDataSeeder.SeedAsync(
            _context,
            _passwordHasher,
            adminPassword);

        // Assert
        var department = await _context.Departments
            .SingleAsync();

        Assert.Equal("Technical Support", department.Name);

        var customer = await _context.Users
            .SingleAsync(x => x.Email == "customer@supportpilot.local");

        Assert.Equal(UserRole.Customer, customer.Role);

        var admin = await _context.Users
            .SingleAsync(x => x.Email == "admin@supportpilot.local");

        Assert.Equal(UserRole.Admin, admin.Role);

        _passwordHasher.Received(1).Hash(adminPassword);
    }

    [Fact]
    public async Task SeedAsync_WhenDataAlreadyExists_ShouldNotCreateDuplicates()
    {
        // Arrange
        var department = new Department(
            "Existing Department",
            "Existing description");

        var customer = new User(
            "Existing",
            "Customer",
            "customer@supportpilot.local");

        var admin = new User(
            "Existing",
            "Admin",
            "admin@supportpilot.local",
            UserRole.Admin);

        admin.SetPasswordHash("existing-hash");

        _context.Departments.Add(department);
        _context.Users.AddRange(customer, admin);

        await _context.SaveChangesAsync();

        // Act
        await DevelopmentDataSeeder.SeedAsync(
            _context,
            _passwordHasher,
            "Development123!");

        // Assert
        Assert.Equal(1, await _context.Departments.CountAsync());
        Assert.Equal(2, await _context.Users.CountAsync());

        _passwordHasher.DidNotReceive()
            .Hash(Arg.Any<string>());
    }

    [Fact]
    public async Task SeedAsync_WhenOnlySomeDataExists_ShouldCreateMissingData()
    {
        // Arrange
        var customer = new User(
            "Existing",
            "Customer",
            "customer@supportpilot.local");

        _context.Users.Add(customer);
        await _context.SaveChangesAsync();

        // Act
        await DevelopmentDataSeeder.SeedAsync(
            _context,
            _passwordHasher,
            "Development123!");

        // Assert
        Assert.Single(await _context.Departments.ToListAsync());

        Assert.Equal(2, await _context.Users.CountAsync());

        Assert.True(
            await _context.Users.AnyAsync(
                x => x.Email == "admin@supportpilot.local"));

        _passwordHasher.Received(1).Hash("Development123!");
    }

    [Fact]
    public async Task SeedAsync_CancelledToken_ShouldThrowOperationCanceledException()
    {
        // Arrange
        using var cancellationTokenSource =
            new CancellationTokenSource();

        await cancellationTokenSource.CancelAsync();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => DevelopmentDataSeeder.SeedAsync(
                _context,
                _passwordHasher,
                "Development123!",
                cancellationTokenSource.Token));
    }
}
