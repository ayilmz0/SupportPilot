using NSubstitute;
using SupportPilot.Application.Abstractions.Persistence;
using SupportPilot.Application.Features.Tickets.GetTicketById;
using SupportPilot.Core.Entities;
using SupportPilot.Core.Enums;

namespace SupportPilot.Tests.Features.Tickets.GetTicketById;

public class GetTicketByIdServiceTests
{
    private readonly ITicketRepository _ticketRepository;
    private readonly GetTicketByIdService _service;

    public GetTicketByIdServiceTests()
    {
        _ticketRepository = Substitute.For<ITicketRepository>();
        _service = new GetTicketByIdService(_ticketRepository);
    }

    [Fact]
    public async Task ExecuteAsync_Admin_ShouldReturnTicket()
    {
        // Arrange
        var ticket = new Ticket(
            Guid.NewGuid(),
            "Login problem",
            "Cannot log in.");

        _ticketRepository
            .GetByIdAsync(ticket.Id, Arg.Any<CancellationToken>())
            .Returns(ticket);

        // Act
        var result = await _service.ExecuteAsync(
            ticket.Id,
            Guid.NewGuid(),
            UserRole.Admin);

        // Assert
        Assert.True(result.IsSuccess);

        var returnedTicket = result.Value
            ?? throw new InvalidOperationException("Expected ticket result.");

        Assert.Equal(ticket.Id, returnedTicket.Id);
        Assert.Equal(ticket.Title, returnedTicket.Title);
        Assert.Equal(ticket.Description, returnedTicket.Description);
        Assert.Equal(ticket.CustomerId, returnedTicket.CustomerId);
    }

    [Fact]
    public async Task ExecuteAsync_TicketOwnerCustomer_ShouldReturnTicket()
    {
        // Arrange
        var customerId = Guid.NewGuid();

        var ticket = new Ticket(
            customerId,
            "Login problem",
            "Cannot log in.");

        _ticketRepository
            .GetByIdAsync(ticket.Id, Arg.Any<CancellationToken>())
            .Returns(ticket);

        // Act
        var result = await _service.ExecuteAsync(
            ticket.Id,
            customerId,
            UserRole.Customer);

        // Assert
        Assert.True(result.IsSuccess);

        var returnedTicket = result.Value
            ?? throw new InvalidOperationException("Expected ticket result.");

        Assert.Equal(ticket.Id, returnedTicket.Id);
        Assert.Equal(customerId, returnedTicket.CustomerId);
    }

    [Fact]
    public async Task ExecuteAsync_AssignedAgent_ShouldReturnTicket()
    {
        // Arrange
        var agentId = Guid.NewGuid();

        var ticket = new Ticket(
            Guid.NewGuid(),
            "Login problem",
            "Cannot log in.");

        ticket.AssignTo(agentId, Guid.NewGuid());

        _ticketRepository
            .GetByIdAsync(ticket.Id, Arg.Any<CancellationToken>())
            .Returns(ticket);

        // Act
        var result = await _service.ExecuteAsync(
            ticket.Id,
            agentId,
            UserRole.SupportAgent);

        // Assert
        Assert.True(result.IsSuccess);

        var returnedTicket = result.Value
            ?? throw new InvalidOperationException("Expected ticket result.");

        Assert.Equal(ticket.Id, returnedTicket.Id);
        Assert.Equal(agentId, returnedTicket.AssignedAgentId);
    }

    [Fact]
    public async Task ExecuteAsync_AnotherCustomer_ShouldReturnFailure()
    {
        // Arrange
        var ticket = new Ticket(
            Guid.NewGuid(),
            "Login problem",
            "Cannot log in.");

        _ticketRepository
            .GetByIdAsync(ticket.Id, Arg.Any<CancellationToken>())
            .Returns(ticket);

        // Act
        var result = await _service.ExecuteAsync(
            ticket.Id,
            Guid.NewGuid(),
            UserRole.Customer);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(
            "Ticket bulunamadı veya erişim izniniz yok.",
            result.Error);
    }

    [Fact]
    public async Task ExecuteAsync_AnotherAgent_ShouldReturnFailure()
    {
        // Arrange
        var ticket = new Ticket(
            Guid.NewGuid(),
            "Login problem",
            "Cannot log in.");

        ticket.AssignTo(Guid.NewGuid(), Guid.NewGuid());

        _ticketRepository
            .GetByIdAsync(ticket.Id, Arg.Any<CancellationToken>())
            .Returns(ticket);

        // Act
        var result = await _service.ExecuteAsync(
            ticket.Id,
            Guid.NewGuid(),
            UserRole.SupportAgent);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(
            "Ticket bulunamadı veya erişim izniniz yok.",
            result.Error);
    }

    [Fact]
    public async Task ExecuteAsync_TicketNotFound_ShouldReturnFailure()
    {
        // Arrange
        var ticketId = Guid.NewGuid();

        _ticketRepository
            .GetByIdAsync(ticketId, Arg.Any<CancellationToken>())
            .Returns((Ticket?)null);

        // Act
        var result = await _service.ExecuteAsync(
            ticketId,
            Guid.NewGuid(),
            UserRole.Admin);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(
            "Ticket bulunamadı veya erişim izniniz yok.",
            result.Error);
    }

    [Fact]
    public async Task ExecuteAsync_EmptyTicketId_ShouldReturnFailure()
    {
        // Act
        var result = await _service.ExecuteAsync(
            Guid.Empty,
            Guid.NewGuid(),
            UserRole.Admin);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Geçersiz kimlik bilgisi.", result.Error);

        await _ticketRepository
            .DidNotReceive()
            .GetByIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_EmptyRequesterId_ShouldReturnFailure()
    {
        // Act
        var result = await _service.ExecuteAsync(
            Guid.NewGuid(),
            Guid.Empty,
            UserRole.Admin);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Geçersiz kimlik bilgisi.", result.Error);

        await _ticketRepository
            .DidNotReceive()
            .GetByIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_InvalidRole_ShouldReturnFailure()
    {
        // Arrange
        var ticket = new Ticket(
            Guid.NewGuid(),
            "Login problem",
            "Cannot log in.");

        _ticketRepository
            .GetByIdAsync(ticket.Id, Arg.Any<CancellationToken>())
            .Returns(ticket);

        // Act
        var result = await _service.ExecuteAsync(
            ticket.Id,
            Guid.NewGuid(),
            (UserRole)999);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(
            "Ticket bulunamadı veya erişim izniniz yok.",
            result.Error);
    }
}
