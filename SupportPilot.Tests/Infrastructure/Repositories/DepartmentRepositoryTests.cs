using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SupportPilot.Core.Entities;
using SupportPilot.Infrastructure.Data;
using SupportPilot.Infrastructure.Repositories;

namespace SupportPilot.Tests.Infrastructure.Repositories;

public sealed class DepartmentRepositoryTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private AppDbContext _context = null!;
    private DepartmentRepository _repository = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);

        await _context.Database.EnsureCreatedAsync();

        _repository = new DepartmentRepository(_context);
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task GetAllActiveAsync_ShouldReturnOnlyActiveDepartments()
    {
        // Arrange
        var activeDepartment = new Department(
            "Technical Support",
            "Technical issues");

        var inactiveDepartment = new Department(
            "Billing",
            "Payment issues");

        inactiveDepartment.Deactivate();

        _context.Departments.AddRange(
            activeDepartment,
            inactiveDepartment);

        await _context.SaveChangesAsync();

        // Act
        var result = await _repository.GetAllActiveAsync();

        // Assert
        var department = Assert.Single(result);

        Assert.Equal(activeDepartment.Id, department.Id);
        Assert.True(department.IsActive);
    }

    [Fact]
    public async Task GetAllActiveAsync_ShouldOrderDepartmentsByName()
    {
        // Arrange
        var departmentC = new Department("Technical", "Technical support");
        var departmentA = new Department("Account", "Account support");
        var departmentB = new Department("Billing", "Billing support");

        _context.Departments.AddRange(
            departmentC,
            departmentA,
            departmentB);

        await _context.SaveChangesAsync();

        // Act
        var result = await _repository.GetAllActiveAsync();

        // Assert
        Assert.Collection(
            result,
            item => Assert.Equal("Account", item.Name),
            item => Assert.Equal("Billing", item.Name),
            item => Assert.Equal("Technical", item.Name));
    }

    [Fact]
    public async Task GetAllActiveAsync_WhenNoActiveDepartments_ShouldReturnEmptyList()
    {
        // Arrange
        var department = new Department(
            "Inactive Department",
            "Inactive description");

        department.Deactivate();

        _context.Departments.Add(department);
        await _context.SaveChangesAsync();

        // Act
        var result = await _repository.GetAllActiveAsync();

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public async Task GetByIdAsync_ExistingDepartment_ShouldReturnDepartment()
    {
        // Arrange
        var department = new Department(
            "Technical Support",
            "Technical issues");

        _context.Departments.Add(department);
        await _context.SaveChangesAsync();

        // Act
        var result = await _repository.GetByIdAsync(department.Id);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(department.Id, result.Id);
        Assert.Equal(department.Name, result.Name);
    }

    [Fact]
    public async Task GetByIdAsync_NonExistingDepartment_ShouldReturnNull()
    {
        // Arrange
        var departmentId = Guid.NewGuid();

        // Act
        var result = await _repository.GetByIdAsync(departmentId);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task UpdateAsync_ShouldMarkDepartmentAsModified()
    {
        // Arrange
        var department = new Department(
            "Technical Support",
            "Old description");

        _context.Departments.Add(department);
        await _context.SaveChangesAsync();

        department.Update(
            "Updated Technical Support",
            "Updated description");

        // Act
        await _repository.UpdateAsync(department);

        // Assert
        var entry = _context.Entry(department);

        Assert.Equal(
            EntityState.Modified,
            entry.State);
    }

    [Fact]
    public async Task SaveChangesAsync_ShouldPersistDepartmentChanges()
    {
        // Arrange
        var department = new Department(
            "Technical Support",
            "Old description");

        _context.Departments.Add(department);
        await _context.SaveChangesAsync();

        department.Update(
            "Updated Technical Support",
            "Updated description");

        await _repository.UpdateAsync(department);

        // Act
        await _repository.SaveChangesAsync();

        // Assert
        var savedDepartment = await _context.Departments
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == department.Id);

        Assert.NotNull(savedDepartment);
        Assert.Equal("Updated Technical Support", savedDepartment.Name);
        Assert.Equal("Updated description", savedDepartment.Description);
    }

    [Fact]
    public async Task UpdateAsync_CancelledToken_ShouldThrowOperationCanceledException()
    {
        // Arrange
        var department = new Department(
            "Technical Support",
            "Technical issues");

        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _repository.UpdateAsync(
                department,
                cancellationTokenSource.Token));
    }

    [Fact]
    public async Task GetAllActiveAsync_CancelledToken_ShouldThrowOperationCanceledException()
    {
        // Arrange
        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _repository.GetAllActiveAsync(
                cancellationTokenSource.Token));
    }

    [Fact]
    public async Task GetAllActiveAsync_ShouldReturnUntrackedDepartments()
    {
        // Arrange
        var department = new Department(
            "Technical Support",
            "Technical issues");

        _context.Departments.Add(department);
        await _context.SaveChangesAsync();

        _context.ChangeTracker.Clear();

        // Act
        var result = await _repository.GetAllActiveAsync();

        // Assert
        var returnedDepartment = Assert.Single(result);

        Assert.Equal(
            EntityState.Detached,
            _context.Entry(returnedDepartment).State);
    }

    [Fact]
    public async Task GetByIdAsync_CancelledToken_ShouldThrowOperationCanceledException()
    {
        // Arrange
        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _repository.GetByIdAsync(
                Guid.NewGuid(),
                cancellationTokenSource.Token));
    }

    [Fact]
    public async Task GetByIdAsync_ShouldReturnTrackedDepartment()
    {
        // Arrange
        var department = new Department(
            "Technical Support",
            "Technical issues");

        _context.Departments.Add(department);
        await _context.SaveChangesAsync();

        _context.ChangeTracker.Clear();

        // Act
        var result = await _repository.GetByIdAsync(department.Id);

        // Assert
        Assert.NotNull(result);

        Assert.Equal(
            EntityState.Unchanged,
            _context.Entry(result).State);
    }

    [Fact]
    public async Task SaveChangesAsync_CancelledToken_ShouldThrowOperationCanceledException()
    {
        // Arrange
        var department = new Department(
            "Technical Support",
            "Original description");

        _context.Departments.Add(department);
        await _context.SaveChangesAsync();

        department.Update(
            "Updated Technical Support",
            "Updated description");

        await _repository.UpdateAsync(department);

        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _repository.SaveChangesAsync(
                cancellationTokenSource.Token));

        _context.ChangeTracker.Clear();

        var savedDepartment = await _context.Departments
            .AsNoTracking()
            .FirstAsync(x => x.Id == department.Id);

        Assert.Equal("Technical Support", savedDepartment.Name);
        Assert.Equal("Original description", savedDepartment.Description);
    }
}
