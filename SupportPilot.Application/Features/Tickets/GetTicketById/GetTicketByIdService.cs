using SupportPilot.Application.Abstractions.Persistence;
using SupportPilot.Application.Common.Results;
using SupportPilot.Core.Enums;

namespace SupportPilot.Application.Features.Tickets.GetTicketById;

public sealed class GetTicketByIdService
{
    private readonly ITicketRepository _ticketRepository;

    public GetTicketByIdService(ITicketRepository ticketRepository)
    {
        _ticketRepository = ticketRepository;
    }

    public async Task<Result<GetTicketByIdResponse>> ExecuteAsync(
        Guid id,
        Guid requesterId,
        UserRole requesterRole,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (id == Guid.Empty || requesterId == Guid.Empty)
        {
            return Result<GetTicketByIdResponse>.Failure(
                "Geçersiz kimlik bilgisi.");
        }

        var ticket = await _ticketRepository.GetByIdAsync(
            id,
            cancellationToken);

        if (ticket is null)
        {
            return Result<GetTicketByIdResponse>.Failure(
                "Ticket bulunamadı veya erişim izniniz yok.");
        }

        var hasAccess = requesterRole switch
        {
            UserRole.Admin => true,
            UserRole.SupportAgent =>
                ticket.AssignedAgentId == requesterId,
            UserRole.Customer =>
                ticket.CustomerId == requesterId,
            _ => false
        };

        if (!hasAccess)
        {
            return Result<GetTicketByIdResponse>.Failure(
                "Ticket bulunamadı veya erişim izniniz yok.");
        }

        var response = new GetTicketByIdResponse(
            ticket.Id,
            ticket.Title,
            ticket.Description,
            ticket.Status,
            ticket.Priority,
            ticket.Category,
            ticket.CustomerId,
            ticket.AssignedAgentId,
            ticket.DepartmentId,
            ticket.CreatedAtUtc,
            ticket.UpdatedAtUtc,
            ticket.ResolvedAtUtc,
            ticket.RequiresHumanReview);

        return Result<GetTicketByIdResponse>.Success(response);
    }
}
