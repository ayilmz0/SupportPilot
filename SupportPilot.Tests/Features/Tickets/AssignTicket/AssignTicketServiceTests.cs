using NSubstitute;
using SupportPilot.Application.Abstractions.Persistence;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Application.Features.Tickets.AssignTicket;
using SupportPilot.Core.Entities;
using SupportPilot.Core.Enums;

namespace SupportPilot.Tests.Features.Tickets.AssignTicket;

public class AssignTicketServiceTests
{
    private readonly ITicketRepository _ticketRepository;
    private readonly IUserRepository _userRepository;
    private readonly IDepartmentRepository _departmentRepository;
    private readonly IAgentDepartmentRepository _agentDepartmentRepository;
    private readonly AssignTicketService _service;

    public AssignTicketServiceTests()
    {
        _ticketRepository = Substitute.For<ITicketRepository>();
        _userRepository = Substitute.For<IUserRepository>();
        _departmentRepository = Substitute.For<IDepartmentRepository>();
        _agentDepartmentRepository = Substitute.For<IAgentDepartmentRepository>();

        _service = new AssignTicketService(
            _ticketRepository,
            _userRepository,
            _departmentRepository,
            _agentDepartmentRepository);
    }

    [Fact]
    public async Task ExecuteAsync_ValidAssignment_ShouldAssignTicket()
    {
        // Arrange
        var customerId = Guid.NewGuid();

        var agent = new User(
            "Support",
            "Agent",
            "agent@test.com",
            UserRole.SupportAgent);

        var department = new Department(
            "Technical Support",
            "Technical issues");

        var ticket = new Ticket(
            customerId,
            "Login problem",
            "Cannot log in.");

        _ticketRepository
            .GetByIdForUpdateAsync(ticket.Id, Arg.Any<CancellationToken>())
            .Returns(ticket);

        _userRepository
            .GetByIdAsync(agent.Id, Arg.Any<CancellationToken>())
            .Returns(agent);

        _departmentRepository
            .GetByIdAsync(department.Id, Arg.Any<CancellationToken>())
            .Returns(department);

        _agentDepartmentRepository
            .GetDepartmentIdsByAgentIdAsync(
                agent.Id,
                Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { department.Id });

        // Act
        var result = await _service.ExecuteAsync(
            ticket.Id,
            agent.Id,
            department.Id);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(agent.Id, ticket.AssignedAgentId);
        Assert.Equal(department.Id, ticket.DepartmentId);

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
            Guid.NewGuid());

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
    public async Task ExecuteAsync_EmptyAgentId_ShouldReturnFailure()
    {
        // Act
        var result = await _service.ExecuteAsync(
            Guid.NewGuid(),
            Guid.Empty,
            Guid.NewGuid());

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Geçersiz agent kimliği.", result.Error);

        await _ticketRepository
            .DidNotReceive()
            .GetByIdForUpdateAsync(
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_EmptyDepartmentId_ShouldReturnFailure()
    {
        // Act
        var result = await _service.ExecuteAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.Empty);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Geçersiz department kimliği.", result.Error);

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
            Guid.NewGuid());

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Ticket bulunamadı.", result.Error);

        await _userRepository
            .DidNotReceive()
            .GetByIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>());

        await _ticketRepository
            .DidNotReceive()
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_AgentNotFound_ShouldReturnFailure()
    {
        // Arrange
        var ticket = new Ticket(
            Guid.NewGuid(),
            "Login problem",
            "Cannot log in.");

        var agentId = Guid.NewGuid();

        _ticketRepository
            .GetByIdForUpdateAsync(ticket.Id, Arg.Any<CancellationToken>())
            .Returns(ticket);

        _userRepository
            .GetByIdAsync(agentId, Arg.Any<CancellationToken>())
            .Returns((User?)null);

        // Act
        var result = await _service.ExecuteAsync(
            ticket.Id,
            agentId,
            Guid.NewGuid());

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Agent bulunamadı veya aktif değil.", result.Error);

        await _ticketRepository
            .DidNotReceive()
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_InactiveAgent_ShouldReturnFailure()
    {
        // Arrange
        var ticket = new Ticket(
            Guid.NewGuid(),
            "Login problem",
            "Cannot log in.");

        var agent = new User(
            "Support",
            "Agent",
            "inactive@test.com",
            UserRole.SupportAgent);

        agent.Deactivate();

        _ticketRepository
            .GetByIdForUpdateAsync(ticket.Id, Arg.Any<CancellationToken>())
            .Returns(ticket);

        _userRepository
            .GetByIdAsync(agent.Id, Arg.Any<CancellationToken>())
            .Returns(agent);

        // Act
        var result = await _service.ExecuteAsync(
            ticket.Id,
            agent.Id,
            Guid.NewGuid());

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Agent bulunamadı veya aktif değil.", result.Error);

        await _ticketRepository
            .DidNotReceive()
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_UserIsNotSupportAgent_ShouldReturnFailure()
    {
        // Arrange
        var ticket = new Ticket(
            Guid.NewGuid(),
            "Login problem",
            "Cannot log in.");

        var customer = new User(
            "Test",
            "Customer",
            "customer@test.com",
            UserRole.Customer);

        _ticketRepository
            .GetByIdForUpdateAsync(ticket.Id, Arg.Any<CancellationToken>())
            .Returns(ticket);

        _userRepository
            .GetByIdAsync(customer.Id, Arg.Any<CancellationToken>())
            .Returns(customer);

        // Act
        var result = await _service.ExecuteAsync(
            ticket.Id,
            customer.Id,
            Guid.NewGuid());

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(
            "Ticket yalnızca SupportAgent rolündeki kullanıcılara atanabilir.",
            result.Error);

        await _departmentRepository
            .DidNotReceive()
            .GetByIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>());

        await _ticketRepository
            .DidNotReceive()
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_DepartmentNotFound_ShouldReturnFailure()
    {
        // Arrange
        var ticket = new Ticket(
            Guid.NewGuid(),
            "Login problem",
            "Cannot log in.");

        var agent = new User(
            "Support",
            "Agent",
            "agent@test.com",
            UserRole.SupportAgent);

        var departmentId = Guid.NewGuid();

        _ticketRepository
            .GetByIdForUpdateAsync(ticket.Id, Arg.Any<CancellationToken>())
            .Returns(ticket);

        _userRepository
            .GetByIdAsync(agent.Id, Arg.Any<CancellationToken>())
            .Returns(agent);

        _departmentRepository
            .GetByIdAsync(departmentId, Arg.Any<CancellationToken>())
            .Returns((Department?)null);

        // Act
        var result = await _service.ExecuteAsync(
            ticket.Id,
            agent.Id,
            departmentId);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(
            "Department bulunamadı veya aktif değil.",
            result.Error);

        await _ticketRepository
            .DidNotReceive()
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_InactiveDepartment_ShouldReturnFailure()
    {
        // Arrange
        var ticket = new Ticket(
            Guid.NewGuid(),
            "Login problem",
            "Cannot log in.");

        var agent = new User(
            "Support",
            "Agent",
            "agent@test.com",
            UserRole.SupportAgent);

        var department = new Department(
            "Technical Support",
            "Technical issues");

        department.Deactivate();

        _ticketRepository
            .GetByIdForUpdateAsync(ticket.Id, Arg.Any<CancellationToken>())
            .Returns(ticket);

        _userRepository
            .GetByIdAsync(agent.Id, Arg.Any<CancellationToken>())
            .Returns(agent);

        _departmentRepository
            .GetByIdAsync(department.Id, Arg.Any<CancellationToken>())
            .Returns(department);

        // Act
        var result = await _service.ExecuteAsync(
            ticket.Id,
            agent.Id,
            department.Id);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(
            "Department bulunamadı veya aktif değil.",
            result.Error);

        await _ticketRepository
            .DidNotReceive()
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_AgentNotAssignedToDepartment_ShouldReturnFailure()
    {
        // Arrange
        var ticket = new Ticket(
            Guid.NewGuid(),
            "Login problem",
            "Cannot log in.");

        var agent = new User(
            "Support",
            "Agent",
            "agent@test.com",
            UserRole.SupportAgent);

        var department = new Department(
            "Billing Support",
            "Billing issues");

        _ticketRepository
            .GetByIdForUpdateAsync(
                ticket.Id,
                Arg.Any<CancellationToken>())
            .Returns(ticket);

        _userRepository
            .GetByIdAsync(
                agent.Id,
                Arg.Any<CancellationToken>())
            .Returns(agent);

        _departmentRepository
            .GetByIdAsync(
                department.Id,
                Arg.Any<CancellationToken>())
            .Returns(department);

        _agentDepartmentRepository
            .GetDepartmentIdsByAgentIdAsync(
                agent.Id,
                Arg.Any<CancellationToken>())
            .Returns(new List<Guid>());

        // Act
        var result = await _service.ExecuteAsync(
            ticket.Id,
            agent.Id,
            department.Id);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(
            "Agent seçilen departmana bağlı değil.",
            result.Error);

        Assert.Null(ticket.AssignedAgentId);
        Assert.Null(ticket.DepartmentId);

        await _ticketRepository
            .DidNotReceive()
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
