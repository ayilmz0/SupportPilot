using NSubstitute;
using SupportPilot.Application.Abstractions.Persistence;
using SupportPilot.Application.Features.Tickets.UpdateTicket;
using SupportPilot.Core.Entities;
using SupportPilot.Core.Enums;

namespace SupportPilot.Tests.Features.Tickets.UpdateTicket;

public class UpdateTicketServiceTests
{
    private readonly ITicketRepository _ticketRepository;
    private readonly UpdateTicketService _service;

    public UpdateTicketServiceTests()
    {
        _ticketRepository = Substitute.For<ITicketRepository>();
        _service = new UpdateTicketService(_ticketRepository);
    }

    [Fact]
    public async Task ExecuteAsync_ValidRequest_ShouldUpdateTicket()
    {
        // Arrange
        var customerId = Guid.NewGuid();
        var ticket = new Ticket(
            customerId,
            "Old title",
            "Old description");

        var request = new UpdateTicketRequest(
            "New title",
            "New description");

        _ticketRepository
            .GetByIdForUpdateAsync(
                ticket.Id,
                Arg.Any<CancellationToken>())
            .Returns(ticket);

        // Act
        var result = await _service.ExecuteAsync(
            ticket.Id,
            customerId,
            request);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("New title", ticket.Title);
        Assert.Equal("New description", ticket.Description);
        Assert.NotNull(ticket.UpdatedAtUtc);

        await _ticketRepository
            .Received(1)
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_EmptyTicketId_ShouldReturnFailure()
    {
        // Arrange
        var request = new UpdateTicketRequest(
            "New title",
            "New description");

        // Act
        var result = await _service.ExecuteAsync(
            Guid.Empty,
            Guid.NewGuid(),
            request);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Geçersiz ticket kimliği.", result.Error);

        await _ticketRepository
            .DidNotReceive()
            .GetByIdForUpdateAsync(
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_EmptyCustomerId_ShouldReturnFailure()
    {
        // Arrange
        var request = new UpdateTicketRequest(
            "New title",
            "New description");

        // Act
        var result = await _service.ExecuteAsync(
            Guid.NewGuid(),
            Guid.Empty,
            request);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Geçersiz müşteri kimliği.", result.Error);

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
        var customerId = Guid.NewGuid();

        var request = new UpdateTicketRequest(
            "New title",
            "New description");

        _ticketRepository
            .GetByIdForUpdateAsync(
                ticketId,
                Arg.Any<CancellationToken>())
            .Returns((Ticket?)null);

        // Act
        var result = await _service.ExecuteAsync(
            ticketId,
            customerId,
            request);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Ticket bulunamadı.", result.Error);

        await _ticketRepository
            .DidNotReceive()
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_OtherCustomerTicket_ShouldReturnFailure()
    {
        // Arrange
        var customerId = Guid.NewGuid();
        var anotherCustomerId = Guid.NewGuid();

        var ticket = new Ticket(
            anotherCustomerId,
            "Old title",
            "Old description");

        var request = new UpdateTicketRequest(
            "New title",
            "New description");

        _ticketRepository
            .GetByIdForUpdateAsync(
                ticket.Id,
                Arg.Any<CancellationToken>())
            .Returns(ticket);

        // Act
        var result = await _service.ExecuteAsync(
            ticket.Id,
            customerId,
            request);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(
            "Yalnızca kendi ticket'larınızı güncelleyebilirsiniz.",
            result.Error);

        await _ticketRepository
            .DidNotReceive()
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_EmptyTitle_ShouldReturnFailure()
    {
        // Arrange
        var request = new UpdateTicketRequest(
            "   ",
            "New description");

        // Act
        var result = await _service.ExecuteAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            request);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Ticket başlığı boş olamaz.", result.Error);
    }

    [Fact]
    public async Task ExecuteAsync_TitleExceeds200Characters_ShouldReturnFailure()
    {
        // Arrange
        var request = new UpdateTicketRequest(
            new string('A', 201),
            "New description");

        // Act
        var result = await _service.ExecuteAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            request);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(
            "Ticket başlığı 200 karakterden uzun olamaz.",
            result.Error);
    }

    [Fact]
    public async Task ExecuteAsync_EmptyDescription_ShouldReturnFailure()
    {
        // Arrange
        var request = new UpdateTicketRequest(
            "New title",
            "   ");

        // Act
        var result = await _service.ExecuteAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            request);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Ticket açıklaması boş olamaz.", result.Error);
    }

    [Fact]
    public async Task ExecuteAsync_NonPendingTicket_ShouldReturnFailure()
    {
        // Arrange
        var customerId = Guid.NewGuid();

        var ticket = new Ticket(
            customerId,
            "Old title",
            "Old description");

        ticket.ApplyAnalysis(
            TicketCategory.Technical,
            TicketPriority.High,
            Guid.NewGuid());

        var request = new UpdateTicketRequest(
            "New title",
            "New description");

        _ticketRepository
            .GetByIdForUpdateAsync(
                ticket.Id,
                Arg.Any<CancellationToken>())
            .Returns(ticket);

        // Act
        var result = await _service.ExecuteAsync(
            ticket.Id,
            customerId,
            request);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(
            "Only pending tickets can be updated.",
            result.Error);

        await _ticketRepository
            .DidNotReceive()
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
