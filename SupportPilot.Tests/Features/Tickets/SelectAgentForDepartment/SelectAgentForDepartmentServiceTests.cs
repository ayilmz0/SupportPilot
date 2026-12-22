using NSubstitute;
using SupportPilot.Application.Abstractions.Persistence;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Application.Features.AI.Assignment;

namespace SupportPilot.Tests.Features.Tickets.SelectAgentForDepartment;

public class SelectAgentForDepartmentServiceTests
{
    private readonly IAgentDepartmentRepository _agentDepartmentRepository;
    private readonly ITicketRepository _ticketRepository;
    private readonly SelectAgentForDepartmentService _service;

    public SelectAgentForDepartmentServiceTests()
    {
        _agentDepartmentRepository =
            Substitute.For<IAgentDepartmentRepository>();

        _ticketRepository = Substitute.For<ITicketRepository>();

        _service = new SelectAgentForDepartmentService(
            _agentDepartmentRepository,
            _ticketRepository);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldSelectAgentWithLowestWorkload()
    {
        // Arrange
        var departmentId = Guid.NewGuid();
        var agent1 = Guid.NewGuid();
        var agent2 = Guid.NewGuid();
        var agent3 = Guid.NewGuid();

        _agentDepartmentRepository
            .GetAgentIdsByDepartmentIdAsync(
                departmentId,
                Arg.Any<CancellationToken>())
            .Returns(new[] { agent1, agent2, agent3 });

        _ticketRepository
            .GetActiveTicketCountsByAgentIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, int>
            {
                [agent1] = 5,
                [agent2] = 2,
                [agent3] = 8
            });

        // Act
        var result = await _service.ExecuteAsync(departmentId);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(agent2, result.Value);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldSelectAgentWithZeroTickets()
    {
        // Arrange
        var departmentId = Guid.NewGuid();
        var agent1 = Guid.NewGuid();
        var agent2 = Guid.NewGuid();

        _agentDepartmentRepository
            .GetAgentIdsByDepartmentIdAsync(
                departmentId,
                Arg.Any<CancellationToken>())
            .Returns(new[] { agent1, agent2 });

        _ticketRepository
            .GetActiveTicketCountsByAgentIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, int>
            {
                [agent1] = 3
            });

        // Act
        var result = await _service.ExecuteAsync(departmentId);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(agent2, result.Value);
    }

    [Fact]
    public async Task ExecuteAsync_EqualWorkload_ShouldSelectAgentByGuid()
    {
        // Arrange
        var departmentId = Guid.NewGuid();
        var agent1 = Guid.NewGuid();
        var agent2 = Guid.NewGuid();

        var expectedAgent = new[] { agent1, agent2 }.Min();

        _agentDepartmentRepository
            .GetAgentIdsByDepartmentIdAsync(
                departmentId,
                Arg.Any<CancellationToken>())
            .Returns(new[] { agent1, agent2 });

        _ticketRepository
            .GetActiveTicketCountsByAgentIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, int>
            {
                [agent1] = 2,
                [agent2] = 2
            });

        // Act
        var result = await _service.ExecuteAsync(departmentId);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(expectedAgent, result.Value);
    }

    [Fact]
    public async Task ExecuteAsync_NoAgentsInDepartment_ShouldReturnFailure()
    {
        // Arrange
        var departmentId = Guid.NewGuid();

        _agentDepartmentRepository
            .GetAgentIdsByDepartmentIdAsync(
                departmentId,
                Arg.Any<CancellationToken>())
            .Returns(Array.Empty<Guid>());

        // Act
        var result = await _service.ExecuteAsync(departmentId);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(
            "No active support agents are assigned to this department.",
            result.Error);

        await _ticketRepository
            .DidNotReceive()
            .GetActiveTicketCountsByAgentIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_EmptyDepartmentId_ShouldReturnFailure()
    {
        // Act
        var result = await _service.ExecuteAsync(Guid.Empty);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("Department ID cannot be empty.", result.Error);

        await _agentDepartmentRepository
            .DidNotReceive()
            .GetAgentIdsByDepartmentIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>());
    }
}
