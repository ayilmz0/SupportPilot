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
}

function TicketList({
  role,
  onSelectTicket,
  onCreateTicket,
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
  }, [filters, searchTerm, requestVersion]);

  function updateFilter<K extends keyof TicketFilters>(
    key: K,
    value: TicketFilters[K]
  ) {
    setFilters((previous) => ({
      ...previous,
      [key]: value,
      page: 1,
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

  const isCustomer = role === "Customer";
  const isAdmin = role === "Admin";

  return (
    <section>
      <div>
        <h2>Tickets</h2>

        {isCustomer && (
          <button
            type="button"
            onClick={onCreateTicket}
          >
            Create Ticket
          </button>
        )}
      </div>

      <div>
        <label htmlFor="ticket-search">Search</label>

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
          placeholder="Search tickets..."
        />

        {isAdmin && (
          <>
            <label htmlFor="ticket-human-review">
              Human Review
            </label>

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
              <option value="">All Tickets</option>
              <option value="true">Requires Human Review</option>
              <option value="false">Normal Tickets</option>
            </select>
          </>
        )}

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
              <option key={key} value={value}>
                {key}
              </option>
            ))}
        </select>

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
              <option key={key} value={value}>
                {key}
              </option>
            ))}
        </select>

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
              <option key={key} value={value}>
                {key}
              </option>
            ))}
        </select>
      </div>

      {error && (
        <p role="alert" style={{ color: "red" }}>
          {error}
        </p>
      )}

      {loading ? (
        <p>Loading tickets...</p>
      ) : tickets.length === 0 ? (
        <p>No tickets found.</p>
      ) : (
        <table>
          <thead>
            <tr>
              <th>Title</th>
              <th>Status</th>
              <th>Priority</th>
              <th>Category</th>

              {isAdmin && <th>Human Review</th>}

              <th>Created At</th>
              <th>Action</th>
            </tr>
          </thead>

          <tbody>
            {tickets.map((ticket) => (
              <tr key={ticket.id}>
                <td>{ticket.title}</td>

                <td>
                  {getStatusLabel(ticket.status)}
                </td>

                <td>
                  {getPriorityLabel(ticket.priority)}
                </td>

                <td>
                  {getCategoryLabel(ticket.category)}
                </td>

                {isAdmin && (
                  <td>
                    {ticket.requiresHumanReview
                      ? "Requires Review"
                      : "No"}
                  </td>
                )}

                <td>
                  {new Date(
                    ticket.createdAtUtc
                  ).toLocaleString()}
                </td>

                <td>
                  <button
                    type="button"
                    onClick={() => onSelectTicket(ticket.id)}
                  >
                    View Details
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}

      {pagination && (
        <div>
          <p>
            Page {pagination.currentPage} of {pagination.totalPages}
            {" | "}
            Total: {pagination.totalCount}
          </p>

          <button
            type="button"
            disabled={
              !pagination.hasPreviousPage || loading
            }
            onClick={() =>
              updateFilter(
                "page",
                pagination.currentPage - 1
              )
            }
          >
            Previous
          </button>

          <button
            type="button"
            disabled={
              !pagination.hasNextPage || loading
            }
            onClick={() =>
              updateFilter(
                "page",
                pagination.currentPage + 1
              )
            }
          >
            Next
          </button>
        </div>
      )}

      <button
        type="button"
        onClick={() =>
          setRequestVersion((version) => version + 1)
        }
        disabled={loading}
      >
        Refresh
      </button>
    </section>
  );
}

export default TicketList;

