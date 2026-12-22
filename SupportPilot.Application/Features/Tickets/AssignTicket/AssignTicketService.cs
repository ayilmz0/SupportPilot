using SupportPilot.Application.Abstractions.Persistence;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Application.Common.Results;
using SupportPilot.Core.Enums;

namespace SupportPilot.Application.Features.Tickets.AssignTicket;

public sealed class AssignTicketService
{
    private readonly ITicketRepository _ticketRepository;
    private readonly IUserRepository _userRepository;
    private readonly IDepartmentRepository _departmentRepository;
    private readonly IAgentDepartmentRepository _agentDepartmentRepository;

    public AssignTicketService(
        ITicketRepository ticketRepository,
        IUserRepository userRepository,
        IDepartmentRepository departmentRepository,
        IAgentDepartmentRepository agentDepartmentRepository)
    {
        _ticketRepository = ticketRepository;
        _userRepository = userRepository;
        _departmentRepository = departmentRepository;
        _agentDepartmentRepository = agentDepartmentRepository;
    }

    public async Task<Result> ExecuteAsync(
        Guid ticketId,
        Guid agentId,
        Guid departmentId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (ticketId == Guid.Empty)
            return Result.Failure("Geçersiz ticket kimliği.");

        if (agentId == Guid.Empty)
            return Result.Failure("Geçersiz agent kimliği.");

        if (departmentId == Guid.Empty)
            return Result.Failure("Geçersiz department kimliği.");

        var ticket = await _ticketRepository.GetByIdForUpdateAsync(
            ticketId,
            cancellationToken);

        if (ticket is null)
            return Result.Failure("Ticket bulunamadı.");

        var agent = await _userRepository.GetByIdAsync(
            agentId,
            cancellationToken);

        if (agent is null || !agent.IsActive)
            return Result.Failure("Agent bulunamadı veya aktif değil.");

        if (agent.Role != UserRole.SupportAgent)
            return Result.Failure(
                "Ticket yalnızca SupportAgent rolündeki kullanıcılara atanabilir.");

        var department = await _departmentRepository.GetByIdAsync(
            departmentId,
            cancellationToken);

        if (department is null || !department.IsActive)
            return Result.Failure(
                "Department bulunamadı veya aktif değil.");

        var departmentIds =
            await _agentDepartmentRepository.GetDepartmentIdsByAgentIdAsync(
                agentId,
                cancellationToken);

        if (!departmentIds.Contains(departmentId))
            return Result.Failure(
                "Agent seçilen departmana bağlı değil.");

        ticket.AssignTo(agentId, departmentId);

        await _ticketRepository.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
