using NSubstitute;
using SupportPilot.Application.Abstractions.Persistence;
using SupportPilot.Application.Features.Tickets.GetAllTickets;
using SupportPilot.Core.Entities;
using SupportPilot.Core.Enums;

namespace SupportPilot.Tests.Features.Tickets.GetAllTickets;

public sealed class GetAllTicketsServiceTests
{
    private readonly ITicketRepository _ticketRepository;
    private readonly GetAllTicketsService _service;

    public GetAllTicketsServiceTests()
    {
        _ticketRepository = Substitute.For<ITicketRepository>();
        _service = new GetAllTicketsService(_ticketRepository);
    }

    [Fact]
    public async Task ExecuteAsync_ValidRequest_ShouldReturnPagedTickets()
    {
        // Arrange
        var customerId = Guid.NewGuid();
        var ticket = new Ticket(
            customerId,
            "Login problem",
            "I cannot log in.");

        _ticketRepository.GetAllAsync(
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<TicketStatus?>(),
            Arg.Any<TicketPriority?>(),
            Arg.Any<TicketCategory?>(),
            Arg.Any<string?>(),
            Arg.Any<Guid>(),
            Arg.Any<UserRole>(),
            Arg.Any<CancellationToken>())
            .Returns(new List<Ticket> { ticket });

        _ticketRepository.CountAsync(
            Arg.Any<TicketStatus?>(),
            Arg.Any<TicketPriority?>(),
            Arg.Any<TicketCategory?>(),
            Arg.Any<string?>(),
            Arg.Any<Guid>(),
            Arg.Any<UserRole>(),
            Arg.Any<CancellationToken>())
            .Returns(25);

        // Act
        var result = await _service.ExecuteAsync(
            2,
            10,
            null,
            null,
            null,
            null,
            customerId,
            UserRole.Customer);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);

        Assert.Single(result.Value.Items);
        Assert.Equal(ticket.Id, result.Value.Items[0].Id);
        Assert.Equal(ticket.Title, result.Value.Items[0].Title);

        Assert.Equal(2, result.Value.CurrentPage);
        Assert.Equal(10, result.Value.PageSize);
        Assert.Equal(25, result.Value.TotalCount);
        Assert.Equal(3, result.Value.TotalPages);
        Assert.True(result.Value.HasPreviousPage);
        Assert.True(result.Value.HasNextPage);
    }

    [Fact]
    public async Task ExecuteAsync_AdminRole_ShouldPassAdminRoleToRepository()
    {
        // Arrange
        var adminId = Guid.NewGuid();

        _ticketRepository.GetAllAsync(
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<TicketStatus?>(),
            Arg.Any<TicketPriority?>(),
            Arg.Any<TicketCategory?>(),
            Arg.Any<string?>(),
            Arg.Any<Guid>(),
            Arg.Any<UserRole>(),
            Arg.Any<CancellationToken>())
            .Returns(new List<Ticket>());

        _ticketRepository.CountAsync(
            Arg.Any<TicketStatus?>(),
            Arg.Any<TicketPriority?>(),
            Arg.Any<TicketCategory?>(),
            Arg.Any<string?>(),
            Arg.Any<Guid>(),
            Arg.Any<UserRole>(),
            Arg.Any<CancellationToken>())
            .Returns(0);

        // Act
        var result = await _service.ExecuteAsync(
            1, 10, null, null, null, null,
            adminId, UserRole.Admin);

        // Assert
        Assert.True(result.IsSuccess);

        await _ticketRepository.Received(1).GetAllAsync(
            1, 10, null, null, null, null,
            adminId, UserRole.Admin,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_EmptyRequesterId_ShouldReturnFailure()
    {
        // Arrange
        // Act
        var result = await _service.ExecuteAsync(
            1, 10, null, null, null, null,
            Guid.Empty, UserRole.Customer);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Invalid user identity.", result.Error);
    }

    [Fact]
    public async Task ExecuteAsync_InvalidUserRole_ShouldReturnFailure()
    {
        // Arrange
        var requesterId = Guid.NewGuid();

        // Act
        var result = await _service.ExecuteAsync(
            1, 10, null, null, null, null,
            requesterId, (UserRole)999);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Invalid user role.", result.Error);
    }

    [Fact]
    public async Task ExecuteAsync_InvalidPage_ShouldReturnFailure()
    {
        // Arrange
        var requesterId = Guid.NewGuid();

        // Act
        var result = await _service.ExecuteAsync(
            0, 10, null, null, null, null,
            requesterId, UserRole.Customer);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Sayfa numarası 1'den küçük olamaz.", result.Error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public async Task ExecuteAsync_InvalidPageSize_ShouldReturnFailure(int pageSize)
    {
        // Arrange
        var requesterId = Guid.NewGuid();

        // Act
        var result = await _service.ExecuteAsync(
            1, pageSize, null, null, null, null,
            requesterId, UserRole.Customer);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(
            "Sayfa boyutu 1 ile 100 arasında olmalıdır.",
            result.Error);
    }

    [Fact]
    public async Task ExecuteAsync_InvalidStatus_ShouldReturnFailure()
    {
        // Arrange
        var requesterId = Guid.NewGuid();

        // Act
        var result = await _service.ExecuteAsync(
            1, 10, (TicketStatus)999, null, null, null,
            requesterId, UserRole.Customer);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Geçersiz ticket durumu.", result.Error);
    }

    [Fact]
    public async Task ExecuteAsync_InvalidPriority_ShouldReturnFailure()
    {
        // Arrange
        var requesterId = Guid.NewGuid();

        // Act
        var result = await _service.ExecuteAsync(
            1, 10, null, (TicketPriority)999, null, null,
            requesterId, UserRole.Customer);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Geçersiz ticket önceliği.", result.Error);
    }

    [Fact]
    public async Task ExecuteAsync_InvalidCategory_ShouldReturnFailure()
    {
        // Arrange
        var requesterId = Guid.NewGuid();

        // Act
        var result = await _service.ExecuteAsync(
            1, 10, null, null, (TicketCategory)999, null,
            requesterId, UserRole.Customer);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Geçersiz ticket kategorisi.", result.Error);
    }

    [Fact]
    public async Task ExecuteAsync_SearchTermExceeds200Characters_ShouldReturnFailure()
    {
        // Arrange
        var requesterId = Guid.NewGuid();
        var searchTerm = new string('a', 201);

        // Act
        var result = await _service.ExecuteAsync(
            1, 10, null, null, null, searchTerm,
            requesterId, UserRole.Customer);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(
            "Arama metni 200 karakterden uzun olamaz.",
            result.Error);
    }

    [Fact]
    public async Task ExecuteAsync_SearchTermHasWhitespace_ShouldTrimSearchTerm()
    {
        // Arrange
        var requesterId = Guid.NewGuid();
        const string searchTerm = "  login problem  ";

        _ticketRepository.GetAllAsync(
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<TicketStatus?>(),
            Arg.Any<TicketPriority?>(),
            Arg.Any<TicketCategory?>(),
            Arg.Any<string?>(),
            Arg.Any<Guid>(),
            Arg.Any<UserRole>(),
            Arg.Any<CancellationToken>())
            .Returns(new List<Ticket>());

        _ticketRepository.CountAsync(
            Arg.Any<TicketStatus?>(),
            Arg.Any<TicketPriority?>(),
            Arg.Any<TicketCategory?>(),
            Arg.Any<string?>(),
            Arg.Any<Guid>(),
            Arg.Any<UserRole>(),
            Arg.Any<CancellationToken>())
            .Returns(0);

        // Act
        var result = await _service.ExecuteAsync(
            1, 10, null, null, null, searchTerm,
            requesterId, UserRole.Customer);

        // Assert
        Assert.True(result.IsSuccess);

        await _ticketRepository.Received(1).GetAllAsync(
            1, 10, null, null, null, "login problem",
            requesterId, UserRole.Customer,
            Arg.Any<CancellationToken>());

        await _ticketRepository.Received(1).CountAsync(
            null, null, null, "login problem",
            requesterId, UserRole.Customer,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_WhitespaceSearchTerm_ShouldPassNullToRepository()
    {
        // Arrange
        var requesterId = Guid.NewGuid();

        _ticketRepository.GetAllAsync(
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<TicketStatus?>(),
            Arg.Any<TicketPriority?>(),
            Arg.Any<TicketCategory?>(),
            Arg.Any<string?>(),
            Arg.Any<Guid>(),
            Arg.Any<UserRole>(),
            Arg.Any<CancellationToken>())
            .Returns(new List<Ticket>());

        _ticketRepository.CountAsync(
            Arg.Any<TicketStatus?>(),
            Arg.Any<TicketPriority?>(),
            Arg.Any<TicketCategory?>(),
            Arg.Any<string?>(),
            Arg.Any<Guid>(),
            Arg.Any<UserRole>(),
            Arg.Any<CancellationToken>())
            .Returns(0);

        // Act
        var result = await _service.ExecuteAsync(
            1, 10, null, null, null, "   ",
            requesterId, UserRole.Customer);

        // Assert
        Assert.True(result.IsSuccess);

        await _ticketRepository.Received(1).GetAllAsync(
            1, 10, null, null, null, null,
            requesterId, UserRole.Customer,
            Arg.Any<CancellationToken>());
    }
}
