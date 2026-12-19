using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using SupportPilot.Application.Abstractions.Persistence;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Application.Features.Tickets.CreateTicket;
using SupportPilot.Application.Features.Tickets.GetTicketById;
using SupportPilot.Application.Features.Tickets.GetAllTickets;
using SupportPilot.Application.Features.Tickets.AssignTicket;
using SupportPilot.Application.Features.Tickets.UpdateTicket;
using SupportPilot.Application.Features.Tickets.UpdateTicketStatus;
using SupportPilot.Application.Features.Tickets.AnalyzeTicket;
using SupportPilot.Core.Entities;
using SupportPilot.Core.Enums;
using SupportPilot.WebAPI.Controllers;
using Xunit;
using Microsoft.Extensions.Logging;
using SupportPilot.Application.Events.Tickets;

namespace SupportPilot.Tests.WebAPI;

public class TicketsControllerTests
{
    private readonly ITicketRepository _ticketRepository;
    private readonly IUserRepository _userRepository;
    private readonly IDepartmentRepository _departmentRepository;
    private readonly TicketsController _controller;

    private readonly Guid _customerId = Guid.NewGuid();
    private readonly Guid _agentId = Guid.NewGuid();
    private readonly Guid _departmentId = Guid.NewGuid();
    private readonly Guid _ticketId = Guid.NewGuid();
    private readonly IMessagePublisher _messagePublisher;
    private readonly ILogger<CreateTicketService> _logger;

    public TicketsControllerTests()
    {
        _ticketRepository = Substitute.For<ITicketRepository>();
        _userRepository = Substitute.For<IUserRepository>();
        _departmentRepository = Substitute.For<IDepartmentRepository>();
        _messagePublisher = Substitute.For<IMessagePublisher>();
        _logger = Substitute.For<ILogger<CreateTicketService>>();

        _controller = CreateController(
            _customerId,
            UserRole.Customer);
    }

    private TicketsController CreateController(
        Guid? userId = null,
        UserRole? role = null)
    {
        var claims = new List<Claim>();

        if (userId.HasValue)
        {
            claims.Add(new Claim(
                ClaimTypes.NameIdentifier,
                userId.Value.ToString()));
        }

        if (role.HasValue)
        {
            claims.Add(new Claim(
                ClaimTypes.Role,
                role.Value.ToString()));
        }

        var identity = new ClaimsIdentity(
            claims,
            authenticationType: "Test");

        var principal = new ClaimsPrincipal(identity);

        var controller = new TicketsController(
            new CreateTicketService(
                _ticketRepository,
                _messagePublisher,
                _logger),
            new GetTicketByIdService(_ticketRepository),
            new GetAllTicketsService(_ticketRepository),
            new AssignTicketService(
                _ticketRepository,
                _userRepository,
                _departmentRepository),
            new UpdateTicketStatusService(_ticketRepository),
            new AnalyzeTicketService(_ticketRepository),
            new UpdateTicketService(_ticketRepository));

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = principal
            }
        };

        return controller;
    }

    private Ticket CreateTicket()
    {
        return new Ticket(
            _customerId,
            "Test ticket",
            "Test description");
    }

    // CREATE

    [Fact]
    public async Task Create_WhenValidRequest_ReturnsCreated()
    {
        // Arrange
        _ticketRepository
            .CustomerExistsAsync(
                _customerId,
                Arg.Any<CancellationToken>())
            .Returns(true);

        _ticketRepository
            .AddAsync(
                Arg.Any<Ticket>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var request = new CreateTicketRequest(
            "Test ticket",
            "Test description");

        // Act
        var result = await _controller.Create(
            request,
            CancellationToken.None);

        // Assert
        var createdResult =
            Assert.IsType<CreatedAtActionResult>(result);

        Assert.Equal(201, createdResult.StatusCode);

        await _ticketRepository.Received(1)
            .AddAsync(
                Arg.Any<Ticket>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_WhenUserIdentityIsInvalid_ReturnsUnauthorized()
    {
        // Arrange
        var controller = CreateController();

        var request = new CreateTicketRequest(
            "Test ticket",
            "Test description");

        // Act
        var result = await controller.Create(
            request,
            CancellationToken.None);

        // Assert
        Assert.IsType<UnauthorizedObjectResult>(result);

        await _ticketRepository.DidNotReceive()
            .AddAsync(
                Arg.Any<Ticket>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create_WhenCustomerDoesNotExist_ReturnsBadRequest()
    {
        // Arrange
        _ticketRepository
            .CustomerExistsAsync(
                _customerId,
                Arg.Any<CancellationToken>())
            .Returns(false);

        var request = new CreateTicketRequest(
            "Test ticket",
            "Test description");

        // Act
        var result = await _controller.Create(
            request,
            CancellationToken.None);

        // Assert
        Assert.IsType<BadRequestObjectResult>(result);
    }

    // UPDATE

    [Fact]
    public async Task Update_WhenValidRequest_ReturnsOk()
    {
        // Arrange
        var ticket = CreateTicket();

        _ticketRepository
            .GetByIdForUpdateAsync(
                _ticketId,
                Arg.Any<CancellationToken>())
            .Returns(ticket);

        _ticketRepository
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var request = new UpdateTicketRequest(
            "Updated title",
            "Updated description");

        // Act
        var result = await _controller.Update(
            _ticketId,
            request,
            CancellationToken.None);

        // Assert
        Assert.IsType<OkObjectResult>(result);

        Assert.Equal("Updated title", ticket.Title);

        await _ticketRepository.Received(1)
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_WhenUserIdentityIsInvalid_ReturnsUnauthorized()
    {
        // Arrange
        var controller = CreateController();

        var request = new UpdateTicketRequest(
            "Updated title",
            "Updated description");

        // Act
        var result = await controller.Update(
            _ticketId,
            request,
            CancellationToken.None);

        // Assert
        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task Update_WhenTicketDoesNotBelongToCustomer_ReturnsBadRequest()
    {
        // Arrange
        var ticket = new Ticket(
            Guid.NewGuid(),
            "Other customer ticket",
            "Description");

        _ticketRepository
            .GetByIdForUpdateAsync(
                _ticketId,
                Arg.Any<CancellationToken>())
            .Returns(ticket);

        var request = new UpdateTicketRequest(
            "Updated title",
            "Updated description");

        // Act
        var result = await _controller.Update(
            _ticketId,
            request,
            CancellationToken.None);

        // Assert
        Assert.IsType<BadRequestObjectResult>(result);

        await _ticketRepository.DidNotReceive()
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // GET BY ID

    [Fact]
    public async Task GetById_WhenTicketExists_ReturnsOk()
    {
        // Arrange
        var ticket = CreateTicket();

        _ticketRepository
            .GetByIdAsync(
                _ticketId,
                Arg.Any<CancellationToken>())
            .Returns(ticket);

        // Act
        var result = await _controller.GetById(
            _ticketId,
            CancellationToken.None);

        // Assert
        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public async Task GetById_WhenUserIdentityIsInvalid_ReturnsUnauthorized()
    {
        // Arrange
        var controller = CreateController();

        // Act
        var result = await controller.GetById(
            _ticketId,
            CancellationToken.None);

        // Assert
        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task GetById_WhenRoleIsInvalid_ReturnsUnauthorized()
    {
        // Arrange
        var controller = new TicketsController(
            new CreateTicketService(
                _ticketRepository,
                _messagePublisher,
                _logger),
            new GetTicketByIdService(_ticketRepository),
            new GetAllTicketsService(_ticketRepository),
            new AssignTicketService(
                _ticketRepository,
                _userRepository,
                _departmentRepository),
            new UpdateTicketStatusService(_ticketRepository),
            new AnalyzeTicketService(_ticketRepository),
            new UpdateTicketService(_ticketRepository));

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(
                    new ClaimsIdentity(
                        new[]
                        {
                            new Claim(
                                ClaimTypes.NameIdentifier,
                                _customerId.ToString()),
                            new Claim(ClaimTypes.Role, "InvalidRole")
                        },
                        "Test"))
            }
        };

        // Act
        var result = await controller.GetById(
            _ticketId,
            CancellationToken.None);

        // Assert
        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task GetById_WhenTicketIsNotFound_ReturnsNotFound()
    {
        // Arrange
        _ticketRepository
            .GetByIdAsync(
                _ticketId,
                Arg.Any<CancellationToken>())
            .Returns((Ticket?)null);

        // Act
        var result = await _controller.GetById(
            _ticketId,
            CancellationToken.None);

        // Assert
        Assert.IsType<NotFoundObjectResult>(result);
    }

    // GET ALL

    [Fact]
    public async Task GetAll_WhenValidRequest_ReturnsOk()
    {
        // Arrange
        var ticket = CreateTicket();

        _ticketRepository
            .GetAllAsync(
                1,
                10,
                null,
                null,
                null,
                null,
                _customerId,
                UserRole.Customer,
                Arg.Any<CancellationToken>())
            .Returns(new List<Ticket> { ticket });

        _ticketRepository
            .CountAsync(
                null,
                null,
                null,
                null,
                _customerId,
                UserRole.Customer,
                Arg.Any<CancellationToken>())
            .Returns(1);

        // Act
        var result = await _controller.GetAll(
            cancellationToken: CancellationToken.None);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);

        Assert.NotNull(okResult.Value);
    }

    [Fact]
    public async Task GetAll_WhenUserIdentityIsInvalid_ReturnsUnauthorized()
    {
        // Arrange
        var controller = CreateController();

        // Act
        var result = await controller.GetAll(
            cancellationToken: CancellationToken.None);

        // Assert
        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task GetAll_WhenRoleIsInvalid_ReturnsUnauthorized()
    {
        // Arrange
        var controller = CreateController();

        var identity = new ClaimsIdentity(
            new[]
            {
                new Claim(
                    ClaimTypes.NameIdentifier,
                    _customerId.ToString()),
                new Claim(ClaimTypes.Role, "InvalidRole")
            },
            "Test");

        controller.ControllerContext.HttpContext.User =
            new ClaimsPrincipal(identity);

        // Act
        var result = await controller.GetAll(
            cancellationToken: CancellationToken.None);

        // Assert
        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task GetAll_WhenPageIsInvalid_ReturnsBadRequest()
    {
        // Act
        var result = await _controller.GetAll(
            page: 0,
            cancellationToken: CancellationToken.None);

        // Assert
        Assert.IsType<BadRequestObjectResult>(result);
    }

    // ASSIGN

    [Fact]
    public async Task Assign_WhenValidRequest_ReturnsOk()
    {
        // Arrange
        var ticket = CreateTicket();

        var agent = new User(
            "Support",
            "Agent",
            "agent@test.com",
            UserRole.SupportAgent);

        var department = new Department(
            "Technical Support",
            "Technical support department");

        _ticketRepository
            .GetByIdForUpdateAsync(
                _ticketId,
                Arg.Any<CancellationToken>())
            .Returns(ticket);

        _userRepository
            .GetByIdAsync(
                _agentId,
                Arg.Any<CancellationToken>())
            .Returns(agent);

        _departmentRepository
            .GetByIdAsync(
                _departmentId,
                Arg.Any<CancellationToken>())
            .Returns(department);

        _ticketRepository
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var controller = CreateController(
            _customerId,
            UserRole.Admin);

        var request = new AssignTicketRequest(
            _agentId,
            _departmentId);

        // Act
        var result = await controller.Assign(
            _ticketId,
            request,
            CancellationToken.None);

        // Assert
        Assert.IsType<OkObjectResult>(result);

        Assert.Equal(_agentId, ticket.AssignedAgentId);
        Assert.Equal(_departmentId, ticket.DepartmentId);

        await _ticketRepository.Received(1)
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Assign_WhenTicketIdIsInvalid_ReturnsBadRequest()
    {
        // Arrange
        var controller = CreateController(
            _customerId,
            UserRole.Admin);

        var request = new AssignTicketRequest(
            _agentId,
            _departmentId);

        // Act
        var result = await controller.Assign(
            Guid.Empty,
            request,
            CancellationToken.None);

        // Assert
        Assert.IsType<BadRequestObjectResult>(result);
    }

    // UPDATE STATUS

    [Fact]
    public async Task UpdateStatus_WhenAgentIdentityIsInvalid_ReturnsUnauthorized()
    {
        // Arrange
        var controller = CreateController();

        var request = new UpdateTicketStatusRequest(
            TicketStatus.InProgress);

        // Act
        var result = await controller.UpdateStatus(
            _ticketId,
            request,
            CancellationToken.None);

        // Assert
        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task UpdateStatus_WhenTransitionIsUnsupported_ReturnsBadRequest()
    {
        // Arrange
        var controller = CreateController(
            _agentId,
            UserRole.SupportAgent);

        var ticket = CreateTicket();
        ticket.AssignTo(_agentId, _departmentId);

        _ticketRepository
            .GetByIdForUpdateAsync(
                _ticketId,
                Arg.Any<CancellationToken>())
            .Returns(ticket);

        var request = new UpdateTicketStatusRequest(
            TicketStatus.Pending);

        // Act
        var result = await controller.UpdateStatus(
            _ticketId,
            request,
            CancellationToken.None);

        // Assert
        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task UpdateStatus_WhenTicketIsAnalyzed_ReturnsOk()
    {
        // Arrange
        var controller = CreateController(
            _agentId,
            UserRole.SupportAgent);

        var ticket = CreateTicket();
        ticket.AssignTo(_agentId, _departmentId);

        _ticketRepository
            .GetByIdForUpdateAsync(
                _ticketId,
                Arg.Any<CancellationToken>())
            .Returns(ticket);

        _ticketRepository
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        // Önce ticket analiz edilir.
        var analyzeRequest = new AnalyzeTicketRequest(
            TicketCategory.Technical,
            TicketPriority.High);

        var analyzeResult = await controller.Analyze(
            _ticketId,
            analyzeRequest,
            CancellationToken.None);

        Assert.IsType<OkObjectResult>(analyzeResult);

        // Ardından InProgress durumuna alınır.
        var statusRequest = new UpdateTicketStatusRequest(
            TicketStatus.InProgress);

        // Act
        var result = await controller.UpdateStatus(
            _ticketId,
            statusRequest,
            CancellationToken.None);

        // Assert
        Assert.IsType<OkObjectResult>(result);
        Assert.Equal(TicketStatus.InProgress, ticket.Status);
    }

    // ANALYZE

    [Fact]
    public async Task Analyze_WhenAgentIdentityIsInvalid_ReturnsUnauthorized()
    {
        // Arrange
        var controller = CreateController();

        var request = new AnalyzeTicketRequest(
            TicketCategory.Technical,
            TicketPriority.High);

        // Act
        var result = await controller.Analyze(
            _ticketId,
            request,
            CancellationToken.None);

        // Assert
        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task Analyze_WhenTicketIsAssignedToAgent_ReturnsOk()
    {
        // Arrange
        var controller = CreateController(
            _agentId,
            UserRole.SupportAgent);

        var ticket = CreateTicket();
        ticket.AssignTo(_agentId, _departmentId);

        _ticketRepository
            .GetByIdForUpdateAsync(
                _ticketId,
                Arg.Any<CancellationToken>())
            .Returns(ticket);

        _ticketRepository
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var request = new AnalyzeTicketRequest(
            TicketCategory.Technical,
            TicketPriority.High);

        // Act
        var result = await controller.Analyze(
            _ticketId,
            request,
            CancellationToken.None);

        // Assert
        Assert.IsType<OkObjectResult>(result);

        Assert.Equal(TicketCategory.Technical, ticket.Category);
        Assert.Equal(TicketPriority.High, ticket.Priority);
    }

    [Fact]
    public async Task Analyze_WhenTicketIsNotAssignedToAgent_ReturnsBadRequest()
    {
        // Arrange
        var controller = CreateController(
            _agentId,
            UserRole.SupportAgent);

        var ticket = CreateTicket();

        _ticketRepository
            .GetByIdForUpdateAsync(
                _ticketId,
                Arg.Any<CancellationToken>())
            .Returns(ticket);

        var request = new AnalyzeTicketRequest(
            TicketCategory.Technical,
            TicketPriority.High);

        // Act
        var result = await controller.Analyze(
            _ticketId,
            request,
            CancellationToken.None);

        // Assert
        Assert.IsType<BadRequestObjectResult>(result);
    }

    // AUTHORIZATION ATTRIBUTES

    [Fact]
    public void Create_ShouldRequireCustomerRole()
    {
        var method = typeof(TicketsController)
            .GetMethod(nameof(TicketsController.Create));

        var attribute = method!
            .GetCustomAttributes(typeof(AuthorizeAttribute), true)
            .Cast<AuthorizeAttribute>()
            .Single();

        Assert.Equal("Customer", attribute.Roles);
    }

    [Fact]
    public void Assign_ShouldRequireAdminRole()
    {
        var method = typeof(TicketsController)
            .GetMethod(nameof(TicketsController.Assign));

        var attribute = method!
            .GetCustomAttributes(typeof(AuthorizeAttribute), true)
            .Cast<AuthorizeAttribute>()
            .Single();

        Assert.Equal("Admin", attribute.Roles);
    }

    [Fact]
    public void Analyze_ShouldRequireSupportAgentRole()
    {
        var method = typeof(TicketsController)
            .GetMethod(nameof(TicketsController.Analyze));

        var attribute = method!
            .GetCustomAttributes(typeof(AuthorizeAttribute), true)
            .Cast<AuthorizeAttribute>()
            .Single();

        Assert.Equal("SupportAgent", attribute.Roles);
    }
}
