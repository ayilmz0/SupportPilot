using Microsoft.Extensions.Logging;
using NSubstitute;
using SupportPilot.Application.Abstractions.Persistence;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Application.Events.Tickets;
using SupportPilot.Application.Features.Tickets.CreateTicket;
using SupportPilot.Core.Entities;

namespace SupportPilot.Tests.Features.Tickets.CreateTicket;

public class CreateTicketServiceTests
{
    private readonly ITicketRepository _ticketRepository;
    private readonly IMessagePublisher _messagePublisher;
    private readonly ILogger<CreateTicketService> _logger;
    private readonly CreateTicketService _service;

    public CreateTicketServiceTests()
    {
        _ticketRepository = Substitute.For<ITicketRepository>();
        _messagePublisher = Substitute.For<IMessagePublisher>();
        _logger = Substitute.For<ILogger<CreateTicketService>>();

        _service = new CreateTicketService(
            _ticketRepository,
            _messagePublisher,
            _logger);
    }

    [Fact]
    public async Task ExecuteAsync_ValidRequest_ShouldCreateTicket()
    {
        // Arrange
        var customerId = Guid.NewGuid();

        var request = new CreateTicketRequest(
            "Login problem",
            "I cannot log in to my account.");

        _ticketRepository
            .CustomerExistsAsync(customerId, Arg.Any<CancellationToken>())
            .Returns(true);

        // Act
        var result = await _service.ExecuteAsync(customerId, request);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.NotEqual(Guid.Empty, result.Value);

        await _ticketRepository
            .Received(1)
            .AddAsync(
                Arg.Is<Ticket>(ticket =>
                    ticket.Title == "Login problem" &&
                    ticket.CustomerId == customerId),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_ValidRequest_ShouldPublishTicketCreatedEvent()
    {
        // Arrange
        var customerId = Guid.NewGuid();

        var request = new CreateTicketRequest(
            "Login problem",
            "I cannot log in to my account.");

        _ticketRepository
            .CustomerExistsAsync(customerId, Arg.Any<CancellationToken>())
            .Returns(true);

        // Act
        var result = await _service.ExecuteAsync(customerId, request);

        // Assert
        Assert.True(result.IsSuccess);

        await _messagePublisher
            .Received(1)
            .PublishAsync(
                Arg.Is<TicketCreatedEvent>(message =>
                    message.TicketId == result.Value &&
                    message.CustomerId == customerId &&
                    message.Title == "Login problem"),
                "ticket.created",
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_WhenEventPublishingFails_ShouldStillReturnSuccess()
    {
        // Arrange
        var customerId = Guid.NewGuid();

        var request = new CreateTicketRequest(
            "Login problem",
            "I cannot log in to my account.");

        _ticketRepository
            .CustomerExistsAsync(customerId, Arg.Any<CancellationToken>())
            .Returns(true);

        _messagePublisher
            .PublishAsync<TicketCreatedEvent>(
                Arg.Any<TicketCreatedEvent>(),
                "ticket.created",
                Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException(
                new InvalidOperationException("RabbitMQ unavailable.")));

        // Act
        var result = await _service.ExecuteAsync(customerId, request);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.NotEqual(Guid.Empty, result.Value);

        await _ticketRepository
            .Received(1)
            .AddAsync(
                Arg.Any<Ticket>(),
                Arg.Any<CancellationToken>());

        await _messagePublisher
            .Received(1)
            .PublishAsync(
                Arg.Any<TicketCreatedEvent>(),
                "ticket.created",
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_EmptyTitle_ShouldReturnFailure()
    {
        // Arrange
        var customerId = Guid.NewGuid();

        var request = new CreateTicketRequest(
            "   ",
            "I cannot log in.");

        // Act
        var result = await _service.ExecuteAsync(customerId, request);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Ticket başlığı boş olamaz.", result.Error);

        await _ticketRepository
            .DidNotReceive()
            .AddAsync(
                Arg.Any<Ticket>(),
                Arg.Any<CancellationToken>());

        await _ticketRepository
            .DidNotReceive()
            .CustomerExistsAsync(
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>());

        await _messagePublisher
            .DidNotReceive()
            .PublishAsync(
                Arg.Any<TicketCreatedEvent>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_NonExistingCustomer_ShouldReturnFailure()
    {
        // Arrange
        var customerId = Guid.NewGuid();

        var request = new CreateTicketRequest(
            "Login problem",
            "I cannot log in.");

        _ticketRepository
            .CustomerExistsAsync(customerId, Arg.Any<CancellationToken>())
            .Returns(false);

        // Act
        var result = await _service.ExecuteAsync(customerId, request);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Müşteri bulunamadı.", result.Error);

        await _ticketRepository
            .DidNotReceive()
            .AddAsync(
                Arg.Any<Ticket>(),
                Arg.Any<CancellationToken>());

        await _messagePublisher
            .DidNotReceive()
            .PublishAsync(
                Arg.Any<TicketCreatedEvent>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_EmptyCustomerId_ShouldReturnFailure()
    {
        // Arrange
        var request = new CreateTicketRequest(
            "Login problem",
            "I cannot log in.");

        // Act
        var result = await _service.ExecuteAsync(
            Guid.Empty,
            request);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Geçersiz müşteri kimliği.", result.Error);

        await _ticketRepository
            .DidNotReceive()
            .AddAsync(
                Arg.Any<Ticket>(),
                Arg.Any<CancellationToken>());

        await _ticketRepository
            .DidNotReceive()
            .CustomerExistsAsync(
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>());

        await _messagePublisher
            .DidNotReceive()
            .PublishAsync(
                Arg.Any<TicketCreatedEvent>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>());
    }
}
