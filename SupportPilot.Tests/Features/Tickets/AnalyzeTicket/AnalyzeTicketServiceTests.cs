using NSubstitute;
using SupportPilot.Application.Abstractions.Persistence;
using SupportPilot.Application.Features.Tickets.AnalyzeTicket;
using SupportPilot.Core.Entities;
using SupportPilot.Core.Enums;

namespace SupportPilot.Tests.Features.Tickets.AnalyzeTicket;

public class AnalyzeTicketServiceTests
{
    private readonly ITicketRepository _ticketRepository;
    private readonly AnalyzeTicketService _service;

    public AnalyzeTicketServiceTests()
    {
        _ticketRepository = Substitute.For<ITicketRepository>();
        _service = new AnalyzeTicketService(_ticketRepository);
    }

    [Fact]
    public async Task ExecuteAsync_ValidRequest_ShouldAnalyzeTicket()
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
            TicketCategory.Technical,
            TicketPriority.High);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(TicketCategory.Technical, ticket.Category);
        Assert.Equal(TicketPriority.High, ticket.Priority);
        Assert.Equal(TicketStatus.Open, ticket.Status);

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
            TicketCategory.Technical,
            TicketPriority.High);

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
            TicketCategory.Technical,
            TicketPriority.High);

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
    public async Task ExecuteAsync_InvalidCategory_ShouldReturnFailure()
    {
        // Act
        var result = await _service.ExecuteAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            (TicketCategory)999,
            TicketPriority.High);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Invalid ticket category.", result.Error);

        await _ticketRepository
            .DidNotReceive()
            .GetByIdForUpdateAsync(
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_InvalidPriority_ShouldReturnFailure()
    {
        // Act
        var result = await _service.ExecuteAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            TicketCategory.Technical,
            (TicketPriority)999);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Invalid ticket priority.", result.Error);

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
            TicketCategory.Technical,
            TicketPriority.High);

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

        var anotherAgentId = Guid.NewGuid();

        _ticketRepository
            .GetByIdForUpdateAsync(ticket.Id, Arg.Any<CancellationToken>())
            .Returns(ticket);

        // Act
        var result = await _service.ExecuteAsync(
            ticket.Id,
            anotherAgentId,
            TicketCategory.Technical,
            TicketPriority.High);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(
            "You can only analyze tickets assigned to you.",
            result.Error);

        await _ticketRepository
            .DidNotReceive()
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_InProgressTicket_ShouldReturnFailure()
    {
        // Arrange
        var agentId = Guid.NewGuid();

        var ticket = new Ticket(
            Guid.NewGuid(),
            "Login problem",
            "Cannot log in.");

        ticket.AssignTo(agentId, Guid.NewGuid());
        ticket.ApplyAnalysis(
            TicketCategory.Technical,
            TicketPriority.High);
        ticket.StartProgress();

        _ticketRepository
            .GetByIdForUpdateAsync(ticket.Id, Arg.Any<CancellationToken>())
            .Returns(ticket);

        // Act
        var result = await _service.ExecuteAsync(
            ticket.Id,
            agentId,
            TicketCategory.Billing,
            TicketPriority.Low);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(
            "Only pending or analyzing tickets can be analyzed.",
            result.Error);

        await _ticketRepository
            .DidNotReceive()
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_ResolvedTicket_ShouldReturnFailure()
    {
        // Arrange
        var agentId = Guid.NewGuid();

        var ticket = new Ticket(
            Guid.NewGuid(),
            "Login problem",
            "Cannot log in.");

        ticket.AssignTo(agentId, Guid.NewGuid());
        ticket.ApplyAnalysis(
            TicketCategory.Technical,
            TicketPriority.High);
        ticket.StartProgress();
        ticket.Resolve();

        _ticketRepository
            .GetByIdForUpdateAsync(ticket.Id, Arg.Any<CancellationToken>())
            .Returns(ticket);

        // Act
        var result = await _service.ExecuteAsync(
            ticket.Id,
            agentId,
            TicketCategory.Billing,
            TicketPriority.Low);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(
            "Only pending or analyzing tickets can be analyzed.",
            result.Error);

        await _ticketRepository
            .DidNotReceive()
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
