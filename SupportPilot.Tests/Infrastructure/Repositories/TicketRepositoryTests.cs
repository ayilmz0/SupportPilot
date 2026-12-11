using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SupportPilot.Core.Entities;
using SupportPilot.Core.Enums;
using SupportPilot.Infrastructure.Data;
using SupportPilot.Infrastructure.Repositories;

namespace SupportPilot.Tests.Infrastructure.Repositories;

public sealed class TicketRepositoryTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private AppDbContext _context = null!;
    private TicketRepository _repository = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);

        await _context.Database.EnsureCreatedAsync();

        _repository = new TicketRepository(_context);
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
        await _connection.DisposeAsync();
    }

    private async Task<Ticket> CreateTicketAsync(
        Guid customerId,
        string title,
        TicketCategory category = TicketCategory.General,
        TicketPriority priority = TicketPriority.Medium)
    {
        var ticket = new Ticket(customerId, title, "Test description");

        if (category != TicketCategory.General ||
            priority != TicketPriority.Medium)
        {
            ticket.ApplyAnalysis(category, priority);
        }

        await _context.Tickets.AddAsync(ticket);
        await _context.SaveChangesAsync();

        return ticket;
    }

    [Fact]
    public async Task AddAsync_ShouldPersistTicket()
    {
        var ticket = new Ticket(
            Guid.NewGuid(), "New ticket", "Description");

        await _repository.AddAsync(ticket);

        var result = await _context.Tickets
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == ticket.Id);

        Assert.NotNull(result);
        Assert.Equal("New ticket", result.Title);
    }

    [Fact]
    public async Task CustomerExistsAsync_ActiveCustomer_ShouldReturnTrue()
    {
        var customer = new User(
            "John", "Doe", "john@example.com");

        await _context.Users.AddAsync(customer);
        await _context.SaveChangesAsync();

        var result = await _repository.CustomerExistsAsync(customer.Id);

        Assert.True(result);
    }

    [Fact]
    public async Task CustomerExistsAsync_InactiveCustomer_ShouldReturnFalse()
    {
        var customer = new User(
            "John", "Doe", "john@example.com");

        customer.Deactivate();

        await _context.Users.AddAsync(customer);
        await _context.SaveChangesAsync();

        var result = await _repository.CustomerExistsAsync(customer.Id);

        Assert.False(result);
    }

    [Fact]
    public async Task CustomerExistsAsync_NonExistingCustomer_ShouldReturnFalse()
    {
        var result = await _repository.CustomerExistsAsync(Guid.NewGuid());

        Assert.False(result);
    }

    [Fact]
    public async Task GetByIdForUpdateAsync_ExistingTicket_ShouldReturnTrackedTicket()
    {
        var ticket = await CreateTicketAsync(
            Guid.NewGuid(), "Existing ticket");

        var result = await _repository.GetByIdForUpdateAsync(ticket.Id);

        Assert.NotNull(result);
        Assert.Equal(ticket.Id, result.Id);
        Assert.Same(ticket, result);
    }

    [Fact]
    public async Task GetByIdForUpdateAsync_NonExistingTicket_ShouldReturnNull()
    {
        var result = await _repository.GetByIdForUpdateAsync(Guid.NewGuid());

        Assert.Null(result);
    }

    [Fact]
    public async Task SaveChangesAsync_ShouldPersistTrackedChanges()
    {
        var ticket = await CreateTicketAsync(
            Guid.NewGuid(), "Original title");

        ticket.UpdateDetails("Updated title", "Updated description");

        await _repository.SaveChangesAsync();

        _context.ChangeTracker.Clear();

        var result = await _context.Tickets
            .AsNoTracking()
            .FirstAsync(x => x.Id == ticket.Id);

        Assert.Equal("Updated title", result.Title);
        Assert.Equal("Updated description", result.Description);
    }

    [Fact]
    public async Task GetAllAsync_CustomerRole_ShouldReturnOnlyOwnTickets()
    {
        var customerId = Guid.NewGuid();

        var ownTicket = await CreateTicketAsync(customerId, "My ticket");

        await CreateTicketAsync(Guid.NewGuid(), "Other ticket");

        var result = await _repository.GetAllAsync(
            1, 10, null, null, null, null,
            customerId, UserRole.Customer);

        var ticket = Assert.Single(result);

        Assert.Equal(ownTicket.Id, ticket.Id);
        Assert.Equal(customerId, ticket.CustomerId);
    }

    [Fact]
    public async Task GetAllAsync_SupportAgentRole_ShouldReturnOnlyAssignedTickets()
    {
        var agentId = Guid.NewGuid();
        var customerId = Guid.NewGuid();

        var assignedTicket = new Ticket(
            customerId, "Assigned ticket", "Description");

        assignedTicket.AssignTo(agentId, Guid.NewGuid());

        var anotherTicket = new Ticket(
            customerId, "Another agent ticket", "Description");

        anotherTicket.AssignTo(Guid.NewGuid(), Guid.NewGuid());

        await _context.Tickets.AddRangeAsync(
            assignedTicket, anotherTicket);

        await _context.SaveChangesAsync();

        var result = await _repository.GetAllAsync(
            1, 10, null, null, null, null,
            agentId, UserRole.SupportAgent);

        var ticket = Assert.Single(result);

        Assert.Equal(assignedTicket.Id, ticket.Id);
        Assert.Equal(agentId, ticket.AssignedAgentId);
    }

    [Fact]
    public async Task GetAllAsync_AdminRole_ShouldReturnAllTickets()
    {
        await CreateTicketAsync(Guid.NewGuid(), "First ticket");
        await CreateTicketAsync(Guid.NewGuid(), "Second ticket");

        var result = await _repository.GetAllAsync(
            1, 10, null, null, null, null,
            Guid.NewGuid(), UserRole.Admin);

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task GetAllAsync_InvalidRole_ShouldReturnEmptyList()
    {
        await CreateTicketAsync(Guid.NewGuid(), "Test ticket");

        var result = await _repository.GetAllAsync(
            1, 10, null, null, null, null,
            Guid.NewGuid(), (UserRole)999);

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetAllAsync_StatusFilter_ShouldReturnMatchingTickets()
    {
        var customerId = Guid.NewGuid();

        var pendingTicket = await CreateTicketAsync(
            customerId, "Pending ticket");

        var openTicket = new Ticket(
            customerId, "Open ticket", "Description");

        openTicket.ApplyAnalysis(
            TicketCategory.Technical,
            TicketPriority.High);

        await _context.Tickets.AddAsync(openTicket);
        await _context.SaveChangesAsync();

        var result = await _repository.GetAllAsync(
            1, 10, TicketStatus.Open, null, null, null,
            customerId, UserRole.Customer);

        var ticket = Assert.Single(result);

        Assert.Equal(openTicket.Id, ticket.Id);
        Assert.NotEqual(pendingTicket.Id, ticket.Id);
    }

    [Fact]
    public async Task GetAllAsync_PriorityFilter_ShouldReturnMatchingTickets()
    {
        var customerId = Guid.NewGuid();

        var highTicket = new Ticket(
            customerId, "High priority", "Description");

        highTicket.ApplyAnalysis(
            TicketCategory.Technical,
            TicketPriority.High);

        await _context.Tickets.AddAsync(highTicket);

        await CreateTicketAsync(customerId, "Normal priority");

        await _context.SaveChangesAsync();

        var result = await _repository.GetAllAsync(
            1, 10, null, TicketPriority.High, null, null,
            customerId, UserRole.Customer);

        var ticket = Assert.Single(result);

        Assert.Equal(TicketPriority.High, ticket.Priority);
    }

    [Fact]
    public async Task GetAllAsync_CategoryFilter_ShouldReturnMatchingTickets()
    {
        var customerId = Guid.NewGuid();

        var technicalTicket = new Ticket(
            customerId, "Technical issue", "Description");

        technicalTicket.ApplyAnalysis(
            TicketCategory.Technical,
            TicketPriority.Medium);

        await _context.Tickets.AddAsync(technicalTicket);

        await CreateTicketAsync(customerId, "General issue");

        await _context.SaveChangesAsync();

        var result = await _repository.GetAllAsync(
            1, 10, null, null, TicketCategory.Technical, null,
            customerId, UserRole.Customer);

        var ticket = Assert.Single(result);

        Assert.Equal(TicketCategory.Technical, ticket.Category);
    }

    [Fact]
    public async Task GetAllAsync_SearchTerm_ShouldReturnMatchingTickets()
    {
        var customerId = Guid.NewGuid();

        var matchingTicket = await CreateTicketAsync(
            customerId, "Cannot login");

        await CreateTicketAsync(customerId, "Payment problem");

        var result = await _repository.GetAllAsync(
            1, 10, null, null, null, "login",
            customerId, UserRole.Customer);

        var ticket = Assert.Single(result);

        Assert.Equal(matchingTicket.Id, ticket.Id);
    }

    [Fact]
    public async Task GetAllAsync_EmptySearchTerm_ShouldNotFilterTickets()
    {
        var customerId = Guid.NewGuid();

        await CreateTicketAsync(customerId, "First ticket");
        await CreateTicketAsync(customerId, "Second ticket");

        var result = await _repository.GetAllAsync(
            1, 10, null, null, null, "   ",
            customerId, UserRole.Customer);

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task GetAllAsync_Pagination_ShouldReturnCorrectPage()
    {
        var customerId = Guid.NewGuid();

        for (var i = 1; i <= 5; i++)
        {
            await CreateTicketAsync(customerId, $"Ticket {i}");
        }

        var result = await _repository.GetAllAsync(
            2, 2, null, null, null, null,
            customerId, UserRole.Customer);

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task GetAllAsync_ShouldOrderByCreatedAtDescending()
    {
        var customerId = Guid.NewGuid();

        var first = await CreateTicketAsync(customerId, "First ticket");
        await Task.Delay(20);
        var second = await CreateTicketAsync(customerId, "Second ticket");

        var result = await _repository.GetAllAsync(
            1, 10, null, null, null, null,
            customerId, UserRole.Customer);

        Assert.Equal(second.Id, result[0].Id);
        Assert.Equal(first.Id, result[1].Id);
    }

    [Fact]
    public async Task CountAsync_CustomerRole_ShouldCountOnlyOwnTickets()
    {
        var customerId = Guid.NewGuid();

        await CreateTicketAsync(customerId, "First ticket");
        await CreateTicketAsync(customerId, "Second ticket");
        await CreateTicketAsync(Guid.NewGuid(), "Other ticket");

        var result = await _repository.CountAsync(
            null, null, null, null,
            customerId, UserRole.Customer);

        Assert.Equal(2, result);
    }

    [Fact]
    public async Task CountAsync_AdminRole_ShouldCountAllTickets()
    {
        await CreateTicketAsync(Guid.NewGuid(), "First ticket");
        await CreateTicketAsync(Guid.NewGuid(), "Second ticket");

        var result = await _repository.CountAsync(
            null, null, null, null,
            Guid.NewGuid(), UserRole.Admin);

        Assert.Equal(2, result);
    }

    [Fact]
    public async Task CountAsync_InvalidRole_ShouldReturnZero()
    {
        await CreateTicketAsync(Guid.NewGuid(), "Test ticket");

        var result = await _repository.CountAsync(
            null, null, null, null,
            Guid.NewGuid(), (UserRole)999);

        Assert.Equal(0, result);
    }

    [Fact]
    public async Task CountAsync_ShouldApplyAllFilters()
    {
        var customerId = Guid.NewGuid();

        var matchingTicket = new Ticket(
            customerId, "Login issue", "Description");

        matchingTicket.ApplyAnalysis(
            TicketCategory.Technical,
            TicketPriority.High);

        await _context.Tickets.AddAsync(matchingTicket);

        var otherTicket = new Ticket(
            customerId, "Payment issue", "Description");

        otherTicket.ApplyAnalysis(
            TicketCategory.Billing,
            TicketPriority.Low);

        await _context.Tickets.AddAsync(otherTicket);
        await _context.SaveChangesAsync();

        var result = await _repository.CountAsync(
            TicketStatus.Open,
            TicketPriority.High,
            TicketCategory.Technical,
            "Login",
            customerId,
            UserRole.Customer);

        Assert.Equal(1, result);
    }

    [Fact]
    public async Task GetByIdAsync_ExistingTicket_ShouldReturnTicket()
    {
        var ticket = await CreateTicketAsync(
            Guid.NewGuid(), "Existing ticket");

        var result = await _repository.GetByIdAsync(ticket.Id);

        Assert.NotNull(result);
        Assert.Equal(ticket.Id, result.Id);
    }

    [Fact]
    public async Task GetByIdAsync_NonExistingTicket_ShouldReturnNull()
    {
        var result = await _repository.GetByIdAsync(Guid.NewGuid());

        Assert.Null(result);
    }


    [Fact]
    public async Task CountAsync_SupportAgentRole_ShouldCountOnlyAssignedTickets()
    {
        var agentId = Guid.NewGuid();
        var customerId = Guid.NewGuid();

        var assignedTicket = new Ticket(
            customerId, "Assigned ticket", "Description");

        assignedTicket.AssignTo(agentId, Guid.NewGuid());

        var anotherTicket = new Ticket(
            customerId, "Another agent ticket", "Description");

        anotherTicket.AssignTo(Guid.NewGuid(), Guid.NewGuid());

        await _context.Tickets.AddRangeAsync(
            assignedTicket, anotherTicket);

        await _context.SaveChangesAsync();

        var result = await _repository.CountAsync(
            null,
            null,
            null,
            null,
            agentId,
            UserRole.SupportAgent);

        Assert.Equal(1, result);
    }


    [Fact]
    public async Task GetByIdAsync_ShouldReturnUntrackedTicket()
    {
        var ticket = await CreateTicketAsync(
            Guid.NewGuid(), "Existing ticket");

        _context.ChangeTracker.Clear();

        var result = await _repository.GetByIdAsync(ticket.Id);

        Assert.NotNull(result);

        var entry = _context.Entry(result);

        Assert.Equal(
            EntityState.Detached,
            entry.State);
    }


    [Fact]
    public async Task GetAllAsync_LastPage_ShouldReturnRemainingTickets()
    {
        var customerId = Guid.NewGuid();

        for (var i = 1; i <= 5; i++)
        {
            await CreateTicketAsync(customerId, $"Ticket {i}");
        }

        var result = await _repository.GetAllAsync(
            3, 2, null, null, null, null,
            customerId, UserRole.Customer);

        var ticket = Assert.Single(result);

        Assert.Equal(customerId, ticket.CustomerId);
    }

    [Fact]
    public async Task GetAllAsync_PageBeyondAvailableRange_ShouldReturnEmptyList()
    {
        var customerId = Guid.NewGuid();

        await CreateTicketAsync(customerId, "First ticket");
        await CreateTicketAsync(customerId, "Second ticket");

        var result = await _repository.GetAllAsync(
            5, 2, null, null, null, null,
            customerId, UserRole.Customer);

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetAllAsync_ShouldReturnUntrackedTickets()
    {
        var customerId = Guid.NewGuid();

        await CreateTicketAsync(customerId, "First ticket");
        await CreateTicketAsync(customerId, "Second ticket");

        _context.ChangeTracker.Clear();

        var result = await _repository.GetAllAsync(
            1, 10, null, null, null, null,
            customerId, UserRole.Customer);

        Assert.NotEmpty(result);

        foreach (var ticket in result)
        {
            Assert.Equal(
                EntityState.Detached,
                _context.Entry(ticket).State);
        }


    }
    [Fact]
    public async Task AddAsync_CancelledToken_ShouldThrowOperationCanceledException()
    {
        // Arrange
        var ticket = new Ticket(
            Guid.NewGuid(),
            "Cancelled ticket",
            "Description");

        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _repository.AddAsync(
                ticket,
                cancellationTokenSource.Token));

        var ticketExists = await _context.Tickets
            .AsNoTracking()
            .AnyAsync(x => x.Id == ticket.Id);

        Assert.False(ticketExists);
    }

    [Fact]
    public async Task CustomerExistsAsync_CancelledToken_ShouldThrowOperationCanceledException()
    {
        // Arrange
        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _repository.CustomerExistsAsync(
                Guid.NewGuid(),
                cancellationTokenSource.Token));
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
    public async Task GetByIdForUpdateAsync_CancelledToken_ShouldThrowOperationCanceledException()
    {
        // Arrange
        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _repository.GetByIdForUpdateAsync(
                Guid.NewGuid(),
                cancellationTokenSource.Token));
    }

    [Fact]
    public async Task GetAllAsync_CancelledToken_ShouldThrowOperationCanceledException()
    {
        // Arrange
        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _repository.GetAllAsync(
                1,
                10,
                null,
                null,
                null,
                null,
                Guid.NewGuid(),
                UserRole.Admin,
                cancellationTokenSource.Token));
    }

    [Fact]
    public async Task CountAsync_CancelledToken_ShouldThrowOperationCanceledException()
    {
        // Arrange
        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _repository.CountAsync(
                null,
                null,
                null,
                null,
                Guid.NewGuid(),
                UserRole.Admin,
                cancellationTokenSource.Token));
    }

    [Fact]
    public async Task SaveChangesAsync_CancelledToken_ShouldThrowOperationCanceledException()
    {
        // Arrange
        var ticket = await CreateTicketAsync(
            Guid.NewGuid(),
            "Original title");

        ticket.UpdateDetails(
            "Updated title",
            "Updated description");

        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _repository.SaveChangesAsync(
                cancellationTokenSource.Token));

        _context.ChangeTracker.Clear();

        var result = await _context.Tickets
            .AsNoTracking()
            .FirstAsync(x => x.Id == ticket.Id);

        Assert.Equal("Original title", result.Title);
    }
}
