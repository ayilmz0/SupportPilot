using Microsoft.EntityFrameworkCore;
using SupportPilot.Application.Abstractions.Persistence;
using SupportPilot.Core.Entities;
using SupportPilot.Core.Enums;
using SupportPilot.Infrastructure.Data;

namespace SupportPilot.Infrastructure.Repositories;

public sealed class TicketRepository : ITicketRepository
{
    private readonly AppDbContext _context;

    public TicketRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(
        Ticket ticket,
        CancellationToken cancellationToken = default)
    {
        await _context.Tickets.AddAsync(ticket, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public Task<bool> CustomerExistsAsync(
        Guid customerId,
        CancellationToken cancellationToken = default)
    {
        return _context.Users.AnyAsync(
            user => user.Id == customerId && user.IsActive,
            cancellationToken);
    }

    public Task<Ticket?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return _context.Tickets
            .AsNoTracking()
            .FirstOrDefaultAsync(
                ticket => ticket.Id == id,
                cancellationToken);
    }

    private IQueryable<Ticket> ApplyFilters(
        IQueryable<Ticket> query,
        TicketStatus? status,
        TicketPriority? priority,
        TicketCategory? category,
        string? searchTerm,
        bool? requiresHumanReview,
        Guid requesterId,
        UserRole requesterRole)
    {
        // Role-based filtering
        switch (requesterRole)
        {
            case UserRole.Customer:
                query = query.Where(ticket =>
                    ticket.CustomerId == requesterId);
                break;

            case UserRole.SupportAgent:
                query = query.Where(ticket =>
                    ticket.AssignedAgentId == requesterId);
                break;

            case UserRole.Admin:
                break;

            default:
                query = query.Where(ticket => false);
                break;
        }

        if (status.HasValue)
        {
            query = query.Where(ticket =>
                ticket.Status == status.Value);
        }

        if (priority.HasValue)
        {
            query = query.Where(ticket =>
                ticket.Priority == priority.Value);
        }

        if (category.HasValue)
        {
            query = query.Where(ticket =>
                ticket.Category == category.Value);
        }

        if (requiresHumanReview.HasValue)
        {
            query = query.Where(ticket =>
                ticket.RequiresHumanReview == requiresHumanReview.Value);
        }

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            query = query.Where(ticket =>
                ticket.Title.Contains(searchTerm));
        }

        return query;
    }

    public async Task<IReadOnlyList<Ticket>> GetAllAsync(
     int page,
     int pageSize,
     TicketStatus? status,
     TicketPriority? priority,
     TicketCategory? category,
     string? searchTerm,
     Guid requesterId,
     UserRole requesterRole,
     CancellationToken cancellationToken = default,
     bool? requiresHumanReview = null)
    {
        return await ApplyFilters(
                _context.Tickets,
                status,
                priority,
                category,
                searchTerm,
                requiresHumanReview,
                requesterId,
                requesterRole)
            .AsNoTracking()
            .OrderByDescending(ticket => ticket.CreatedAtUtc)
            .ThenByDescending(ticket => ticket.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
    }

    public Task<int> CountAsync(
     TicketStatus? status,
     TicketPriority? priority,
     TicketCategory? category,
     string? searchTerm,
     Guid requesterId,
     UserRole requesterRole,
     CancellationToken cancellationToken = default,
     bool? requiresHumanReview = null)
    {
        return ApplyFilters(
                _context.Tickets,
                status,
                priority,
                category,
                searchTerm,
                requiresHumanReview,
                requesterId,
                requesterRole)
            .CountAsync(cancellationToken);
    }

    public Task<Ticket?> GetByIdForUpdateAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return _context.Tickets
            .FirstOrDefaultAsync(
                ticket => ticket.Id == id,
                cancellationToken);
    }

    public async Task SaveChangesAsync(
        CancellationToken cancellationToken = default)
    {
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, int>>
        GetActiveTicketCountsByAgentIdsAsync(
            IReadOnlyCollection<Guid> agentIds,
            CancellationToken cancellationToken = default)
    {
        if (agentIds.Count == 0)
        {
            return new Dictionary<Guid, int>();
        }

        var activeStatuses = new[]
        {
            TicketStatus.Pending,
            TicketStatus.Analyzing,
            TicketStatus.Open,
            TicketStatus.InProgress,
            TicketStatus.WaitingForCustomer
        };

        return await _context.Tickets
            .AsNoTracking()
            .Where(ticket =>
                ticket.AssignedAgentId.HasValue &&
                agentIds.Contains(ticket.AssignedAgentId.Value) &&
                activeStatuses.Contains(ticket.Status))
            .GroupBy(ticket => ticket.AssignedAgentId!.Value)
            .Select(group => new
            {
                AgentId = group.Key,
                TicketCount = group.Count()
            })
            .ToDictionaryAsync(
                item => item.AgentId,
                item => item.TicketCount,
                cancellationToken);
    }
}
