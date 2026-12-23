using NSubstitute;
using SupportPilot.Application.Abstractions.Persistence;
using SupportPilot.Application.Features.Tickets.UpdateTicketStatus;
using SupportPilot.Core.Entities;
using SupportPilot.Core.Enums;

namespace SupportPilot.Tests.Features.Tickets.UpdateTicketStatus;

public class UpdateTicketStatusServiceTests
{
    private readonly ITicketRepository _ticketRepository;
    private readonly UpdateTicketStatusService _service;

    public UpdateTicketStatusServiceTests()
    {
        _ticketRepository = Substitute.For<ITicketRepository>();
        _service = new UpdateTicketStatusService(_ticketRepository);
    }

    [Fact]
    public async Task ExecuteAsync_OpenToInProgress_ShouldUpdateStatus()
    {
        // Arrange
        var agentId = Guid.NewGuid();
        var departmentId = Guid.NewGuid();

        var ticket = new Ticket(
            Guid.NewGuid(),
            "Login problem",
            "Cannot log in.");

        ticket.AssignTo(agentId, departmentId);
        ticket.ApplyAnalysis(
            TicketCategory.Technical,
            TicketPriority.High,
            departmentId);

        _ticketRepository
            .GetByIdForUpdateAsync(ticket.Id, Arg.Any<CancellationToken>())
            .Returns(ticket);

        // Act
        var result = await _service.ExecuteAsync(
            ticket.Id,
            agentId,
            TicketStatus.InProgress);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(TicketStatus.InProgress, ticket.Status);

        await _ticketRepository
            .Received(1)
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_InProgressToResolved_ShouldUpdateStatus()
    {
        // Arrange
        var agentId = Guid.NewGuid();
        var departmentId = Guid.NewGuid();

        var ticket = new Ticket(
            Guid.NewGuid(),
            "Login problem",
            "Cannot log in.");

        ticket.AssignTo(agentId, departmentId);
        ticket.ApplyAnalysis(
            TicketCategory.Technical,
            TicketPriority.High,
            departmentId);

        ticket.StartProgress();

        _ticketRepository
            .GetByIdForUpdateAsync(ticket.Id, Arg.Any<CancellationToken>())
            .Returns(ticket);

        // Act
        var result = await _service.ExecuteAsync(
            ticket.Id,
            agentId,
            TicketStatus.Resolved);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(TicketStatus.Resolved, ticket.Status);
        Assert.NotNull(ticket.ResolvedAtUtc);

        await _ticketRepository
            .Received(1)
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_EmptyTicketId_ShouldReturnFailure()
    {
        // Act
        var result = await _service.ExecuteAsync(
            Guid.Empty,
            Guid.NewGuid(),
            TicketStatus.InProgress);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Invalid ticket ID.", result.Error);

        await _ticketRepository
            .DidNotReceive()
            .GetByIdForUpdateAsync(
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_EmptyAgentId_ShouldReturnFailure()
    {
        // Act
        var result = await _service.ExecuteAsync(
            Guid.NewGuid(),
            Guid.Empty,
            TicketStatus.InProgress);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Invalid agent ID.", result.Error);

        await _ticketRepository
            .DidNotReceive()
            .GetByIdForUpdateAsync(
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_InvalidStatus_ShouldReturnFailure()
    {
        // Act
        var result = await _service.ExecuteAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            (TicketStatus)999);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Invalid ticket status.", result.Error);

        await _ticketRepository
            .DidNotReceive()
            .GetByIdForUpdateAsync(
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_TicketNotFound_ShouldReturnFailure()
    {
        // Arrange
        var ticketId = Guid.NewGuid();

        _ticketRepository
            .GetByIdForUpdateAsync(ticketId, Arg.Any<CancellationToken>())
            .Returns((Ticket?)null);

        // Act
        var result = await _service.ExecuteAsync(
            ticketId,
            Guid.NewGuid(),
            TicketStatus.InProgress);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Ticket not found.", result.Error);

        await _ticketRepository
            .DidNotReceive()
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_TicketAssignedToAnotherAgent_ShouldReturnFailure()
    {
        // Arrange
        var ticket = new Ticket(
            Guid.NewGuid(),
            "Login problem",
            "Cannot log in.");

        ticket.AssignTo(Guid.NewGuid(), Guid.NewGuid());

        _ticketRepository
            .GetByIdForUpdateAsync(ticket.Id, Arg.Any<CancellationToken>())
            .Returns(ticket);

        // Act
        var result = await _service.ExecuteAsync(
            ticket.Id,
            Guid.NewGuid(),
            TicketStatus.InProgress);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(
            "You can only update tickets assigned to you.",
            result.Error);

        await _ticketRepository
            .DidNotReceive()
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_PendingToInProgress_ShouldReturnFailure()
    {
        // Arrange
        var agentId = Guid.NewGuid();

        var ticket = new Ticket(
            Guid.NewGuid(),
            "Login problem",
            "Cannot log in.");

        ticket.AssignTo(agentId, Guid.NewGuid());

        _ticketRepository
            .GetByIdForUpdateAsync(ticket.Id, Arg.Any<CancellationToken>())
            .Returns(ticket);

        // Act
        var result = await _service.ExecuteAsync(
            ticket.Id,
            agentId,
            TicketStatus.InProgress);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(
            "Only open tickets can be moved to in-progress.",
            result.Error);

        await _ticketRepository
            .DidNotReceive()
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_OpenToResolved_ShouldReturnFailure()
    {
        // Arrange
        var agentId = Guid.NewGuid();
        var departmentId = Guid.NewGuid();

        var ticket = new Ticket(
            Guid.NewGuid(),
            "Login problem",
            "Cannot log in.");

        ticket.AssignTo(agentId, departmentId);
        ticket.ApplyAnalysis(
            TicketCategory.Technical,
            TicketPriority.High,
            departmentId);

        _ticketRepository
            .GetByIdForUpdateAsync(ticket.Id, Arg.Any<CancellationToken>())
            .Returns(ticket);

        // Act
        var result = await _service.ExecuteAsync(
            ticket.Id,
            agentId,
            TicketStatus.Resolved);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(
            "Only in-progress tickets can be resolved.",
            result.Error);

        await _ticketRepository
            .DidNotReceive()
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_UnsupportedStatus_ShouldReturnFailure()
    {
        // Arrange
        var agentId = Guid.NewGuid();

        var ticket = new Ticket(
            Guid.NewGuid(),
            "Login problem",
            "Cannot log in.");

        ticket.AssignTo(agentId, Guid.NewGuid());

        _ticketRepository
            .GetByIdForUpdateAsync(ticket.Id, Arg.Any<CancellationToken>())
            .Returns(ticket);

        // Act
        var result = await _service.ExecuteAsync(
            ticket.Id,
            agentId,
            TicketStatus.Closed);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(
            "This status transition is not supported.",
            result.Error);

        await _ticketRepository
            .DidNotReceive()
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
