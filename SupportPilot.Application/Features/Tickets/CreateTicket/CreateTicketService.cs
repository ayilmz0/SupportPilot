using Microsoft.Extensions.Logging;
using SupportPilot.Application.Abstractions.Persistence;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Application.Common.Results;
using SupportPilot.Application.Events.Tickets;
using SupportPilot.Core.Entities;

namespace SupportPilot.Application.Features.Tickets.CreateTicket;

public sealed class CreateTicketService
{
    private const string TicketCreatedRoutingKey = "ticket.created";

    private readonly ITicketRepository _ticketRepository;
    private readonly IMessagePublisher _messagePublisher;
    private readonly ILogger<CreateTicketService> _logger;

    public CreateTicketService(
        ITicketRepository ticketRepository,
        IMessagePublisher messagePublisher,
        ILogger<CreateTicketService> logger)
    {
        _ticketRepository = ticketRepository;
        _messagePublisher = messagePublisher;
        _logger = logger;
    }

    public async Task<Result<Guid>> ExecuteAsync(
        Guid customerId,
        CreateTicketRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (customerId == Guid.Empty)
            return Result<Guid>.Failure("Geçersiz müşteri kimliği.");

        if (string.IsNullOrWhiteSpace(request.Title))
            return Result<Guid>.Failure("Ticket başlığı boş olamaz.");

        if (request.Title.Trim().Length > 200)
            return Result<Guid>.Failure(
                "Ticket başlığı 200 karakterden uzun olamaz.");

        if (string.IsNullOrWhiteSpace(request.Description))
            return Result<Guid>.Failure("Ticket açıklaması boş olamaz.");

        var customerExists = await _ticketRepository.CustomerExistsAsync(
            customerId,
            cancellationToken);

        if (!customerExists)
            return Result<Guid>.Failure("Müşteri bulunamadı.");

        var ticket = new Ticket(
            customerId,
            request.Title.Trim(),
            request.Description.Trim());

        // Önce SQL Server'a kaydet.
        await _ticketRepository.AddAsync(
            ticket,
            cancellationToken);

        // SQL kaydı başarılı olduktan sonra event yayınla.
        var ticketCreatedEvent = new TicketCreatedEvent(
            ticket.Id,
            ticket.CustomerId,
            ticket.Title,
            ticket.CreatedAtUtc);

        try
        {
            await _messagePublisher.PublishAsync(
                ticketCreatedEvent,
                TicketCreatedRoutingKey,
                cancellationToken);
        }
        catch (Exception exception)
        {
            // Ticket SQL Server'a kaydedildi.
            // RabbitMQ hatası nedeniyle başarılı işlemi başarısız gösterme.
            _logger.LogError(
                exception,
                "Ticket {TicketId} was saved, but its creation event could not be published.",
                ticket.Id);
        }

        return Result<Guid>.Success(ticket.Id);
    }
}
