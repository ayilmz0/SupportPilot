import { useEffect, useState } from "react";

import { getTickets } from "../../services/ticketService";

import {
  TicketStatus,
  TicketPriority,
  TicketCategory,
} from "../../types/ticket";

import type {
  Ticket,
  TicketFilters,
  PagedResponse,
} from "../../types/ticket";

interface TicketListProps {
  role: string;
  onSelectTicket: (ticketId: string) => void;
  onCreateTicket: () => void;
  refreshVersion: number;
}

function TicketList({
  role,
  onSelectTicket,
  onCreateTicket,
  refreshVersion,
}: TicketListProps) {
  const [tickets, setTickets] = useState<Ticket[]>([]);
  const [pagination, setPagination] =
    useState<PagedResponse<Ticket> | null>(null);

  const [filters, setFilters] = useState<TicketFilters>({
    page: 1,
    pageSize: 10,
  });

  const [searchTerm, setSearchTerm] = useState("");
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");
  const [requestVersion, setRequestVersion] = useState(0);

  useEffect(() => {
    let cancelled = false;

    async function fetchTickets() {
      setLoading(true);
      setError("");

      try {
        const response = await getTickets({
          ...filters,
          searchTerm,
        });

        if (cancelled) return;

        setTickets(response.items);
        setPagination(response);
      } catch (err) {
        if (cancelled) return;

        setError(
          err instanceof Error
            ? err.message
            : "Tickets could not be loaded."
        );
      } finally {
        if (!cancelled) {
          setLoading(false);
        }
      }
    }

    void fetchTickets();

    return () => {
      cancelled = true;
    };
  }, [filters, searchTerm, requestVersion, refreshVersion]);

  function updateFilter<K extends keyof TicketFilters>(
    key: K,
    value: TicketFilters[K]
  ) {
    setFilters((previous) => ({
      ...previous,
      page: 1,
      [key]: value,
    }));
  }

  function getStatusLabel(status: TicketStatus): string {
    return Object.entries(TicketStatus)
      .find(([, value]) => value === status)?.[0] ?? "Unknown";
  }

  function getPriorityLabel(priority: TicketPriority): string {
    return Object.entries(TicketPriority)
      .find(([, value]) => value === priority)?.[0] ?? "Unknown";
  }

  function getCategoryLabel(category: TicketCategory): string {
    return Object.entries(TicketCategory)
      .find(([, value]) => value === category)?.[0] ?? "Unknown";
  }

  function getStatusClass(status: TicketStatus): string {
    const label = getStatusLabel(status).toLowerCase();

    if (label === "open") return "status-badge status-open";
    if (label === "inprogress") return "status-badge status-progress";
    if (label === "resolved") return "status-badge status-resolved";
    if (label === "closed") return "status-badge status-closed";

    return "status-badge";
  }

  function getPriorityClass(priority: TicketPriority): string {
    const label = getPriorityLabel(priority).toLowerCase();

    if (label === "low") return "priority-badge priority-low";
    if (label === "medium") return "priority-badge priority-medium";
    if (label === "high") return "priority-badge priority-high";
    if (label === "critical") return "priority-badge priority-critical";

    return "priority-badge";
  }

  const isCustomer = role === "Customer";
  const isAdmin = role === "Admin";

  return (
    <section className="ticket-list">
      <div className="ticket-toolbar">
        <div>
          <span className="eyebrow">SUPPORT OVERVIEW</span>
          <h2 className="ticket-section-title">All tickets</h2>
          <p className="ticket-section-description">
            Track and manage your support requests.
          </p>
        </div>

        <div className="ticket-toolbar-actions">
          <span className="ticket-total">
            {pagination?.totalCount ?? 0} tickets
          </span>

          {isCustomer && (
            <button
              className="button button-primary"
              type="button"
              onClick={onCreateTicket}
            >
              <span aria-hidden="true">＋</span>
              Create Ticket
            </button>
          )}
        </div>
      </div>

      <div className="ticket-filter-panel">
        <div className="ticket-search-field">
          <label htmlFor="ticket-search">Search tickets</label>
          <div className="search-input-wrapper">
            <span aria-hidden="true">⌕</span>
            <input
              id="ticket-search"
              type="text"
              maxLength={200}
              value={searchTerm}
              onChange={(event) => {
                setSearchTerm(event.target.value);

                setFilters((previous) => ({
                  ...previous,
                  page: 1,
                }));
              }}
              placeholder="Search by ticket title..."
            />
          </div>
        </div>

        <div className="ticket-filter-field">
          <label htmlFor="ticket-status">Status</label>
          <select
            id="ticket-status"
            value={filters.status ?? ""}
            onChange={(event) =>
              updateFilter(
                "status",
                event.target.value
                  ? Number(event.target.value) as TicketStatus
                  : undefined
              )
            }
          >
            <option value="">All statuses</option>
            {Object.entries(TicketStatus)
              .filter(([key]) => Number.isNaN(Number(key)))
              .map(([key, value]) => (
                <option key={key} value={value}>{key}</option>
              ))}
          </select>
        </div>

        <div className="ticket-filter-field">
          <label htmlFor="ticket-priority">Priority</label>
          <select
            id="ticket-priority"
            value={filters.priority ?? ""}
            onChange={(event) =>
              updateFilter(
                "priority",
                event.target.value
                  ? Number(event.target.value) as TicketPriority
                  : undefined
              )
            }
          >
            <option value="">All priorities</option>
            {Object.entries(TicketPriority)
              .filter(([key]) => Number.isNaN(Number(key)))
              .map(([key, value]) => (
                <option key={key} value={value}>{key}</option>
              ))}
          </select>
        </div>

        <div className="ticket-filter-field">
          <label htmlFor="ticket-category">Category</label>
          <select
            id="ticket-category"
            value={filters.category ?? ""}
            onChange={(event) =>
              updateFilter(
                "category",
                event.target.value
                  ? Number(event.target.value) as TicketCategory
                  : undefined
              )
            }
          >
            <option value="">All categories</option>
            {Object.entries(TicketCategory)
              .filter(([key]) => Number.isNaN(Number(key)))
              .map(([key, value]) => (
                <option key={key} value={value}>{key}</option>
              ))}
          </select>
        </div>

        {isAdmin && (
          <div className="ticket-filter-field">
            <label htmlFor="ticket-human-review">Human Review</label>
            <select
              id="ticket-human-review"
              value={
                filters.requiresHumanReview === undefined
                  ? ""
                  : String(filters.requiresHumanReview)
              }
              onChange={(event) =>
                updateFilter(
                  "requiresHumanReview",
                  event.target.value === ""
                    ? undefined
                    : event.target.value === "true"
                )
              }
            >
              <option value="">All tickets</option>
              <option value="true">Requires review</option>
              <option value="false">Normal tickets</option>
            </select>
          </div>
        )}
      </div>

      {error && (
        <div className="alert alert-error ticket-error" role="alert">
          {error}
        </div>
      )}

      <div className="ticket-table-container">
        {loading ? (
          <div className="ticket-state">
            <div className="loading-spinner" />
            <p>Loading tickets...</p>
          </div>
        ) : tickets.length === 0 ? (
          <div className="ticket-state">
            <div className="empty-state-icon">▤</div>
            <h3>No tickets found</h3>
            <p>Try changing your filters or search keywords.</p>
          </div>
        ) : (
          <div className="ticket-table-scroll">
            <table className="ticket-table">
              <thead>
                <tr>
                  <th>Ticket</th>
                  <th>Status</th>
                  <th>Priority</th>
                  <th>Category</th>
                  {isAdmin && <th>Human Review</th>}
                  <th>Created</th>
                  <th>Action</th>
                </tr>
              </thead>

              <tbody>
                {tickets.map((ticket) => (
                  <tr key={ticket.id}>
                    <td>
                      <div className="ticket-title-cell">
                        <span className="ticket-row-icon">#</span>
                        <div>
                          <strong>{ticket.title}</strong>
                          <span>{ticket.id.slice(0, 8)}</span>
                        </div>
                      </div>
                    </td>

                    <td>
                      <span className={getStatusClass(ticket.status)}>
                        {getStatusLabel(ticket.status)}
                      </span>
                    </td>

                    <td>
                      <span className={getPriorityClass(ticket.priority)}>
                        {getPriorityLabel(ticket.priority)}
                      </span>
                    </td>

                    <td>
                      <span className="ticket-category">
                        {getCategoryLabel(ticket.category)}
                      </span>
                    </td>

                    {isAdmin && (
                      <td>
                        {ticket.requiresHumanReview ? (
                          <span className="review-badge review-required">
                            <span className="review-dot" />
                            Required
                          </span>
                        ) : (
                          <span className="review-badge review-normal">
                            Normal
                          </span>
                        )}
                      </td>
                    )}

                    <td>
                      <span className="ticket-date">
                        {new Date(ticket.createdAtUtc).toLocaleDateString()}
                      </span>
                    </td>

                    <td>
                      <button
                        className="ticket-view-button"
                        type="button"
                        onClick={() => onSelectTicket(ticket.id)}
                      >
                        View <span aria-hidden="true">→</span>
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>

      <div className="ticket-pagination">
        <div className="pagination-info">
          Showing <strong>{tickets.length}</strong> of{" "}
          <strong>{pagination?.totalCount ?? 0}</strong> tickets
          {pagination && (
            <span>
              {" "}· Page {pagination.currentPage} of {pagination.totalPages}
            </span>
          )}
        </div>

        <div className="pagination-actions">
          <button
            className="button button-secondary"
            type="button"
            disabled={!pagination?.hasPreviousPage || loading}
            onClick={() =>
              updateFilter("page", pagination!.currentPage - 1)
            }
          >
            ← Previous
          </button>

          <button
            className="button button-secondary"
            type="button"
            disabled={!pagination?.hasNextPage || loading}
            onClick={() =>
              updateFilter("page", pagination!.currentPage + 1)
            }
          >
            Next →
          </button>

          <button
            className="button button-secondary refresh-button"
            type="button"
            onClick={() => setRequestVersion((version) => version + 1)}
            disabled={loading}
          >
            ↻ Refresh
          </button>
        </div>
      </div>
    </section>
  );
}

export default TicketList;

