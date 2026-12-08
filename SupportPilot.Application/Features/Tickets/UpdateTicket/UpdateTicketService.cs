using SupportPilot.Application.Abstractions.Persistence;
using SupportPilot.Application.Common.Results;

namespace SupportPilot.Application.Features.Tickets.UpdateTicket;

public sealed class UpdateTicketService
{
    private readonly ITicketRepository _ticketRepository;

    public UpdateTicketService(ITicketRepository ticketRepository)
    {
        _ticketRepository = ticketRepository;
    }

    public async Task<Result> ExecuteAsync(
        Guid ticketId,
        Guid customerId,
        UpdateTicketRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (ticketId == Guid.Empty)
            return Result.Failure("Geçersiz ticket kimliği.");

        if (customerId == Guid.Empty)
            return Result.Failure("Geçersiz müşteri kimliği.");

        if (string.IsNullOrWhiteSpace(request.Title))
            return Result.Failure("Ticket başlığı boş olamaz.");

        if (request.Title.Trim().Length > 200)
            return Result.Failure(
                "Ticket başlığı 200 karakterden uzun olamaz.");

        if (string.IsNullOrWhiteSpace(request.Description))
            return Result.Failure("Ticket açıklaması boş olamaz.");

        var ticket = await _ticketRepository.GetByIdForUpdateAsync(
            ticketId,
            cancellationToken);

        if (ticket is null)
            return Result.Failure("Ticket bulunamadı.");

        if (ticket.CustomerId != customerId)
            return Result.Failure(
                "Yalnızca kendi ticket'larınızı güncelleyebilirsiniz.");

        try
        {
            ticket.UpdateDetails(
                request.Title,
                request.Description);
        }
        catch (InvalidOperationException exception)
        {
            return Result.Failure(exception.Message);
        }

        await _ticketRepository.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
