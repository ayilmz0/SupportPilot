import { useEffect, useState } from "react";

import {
  getTicketById,
  updateTicket,
  assignTicket,
  updateTicketStatus,
  analyzeTicket,
  getAgents,
  getDepartments,
} from "../../services/ticketService";

import {
  TicketStatus,
  TicketPriority,
  TicketCategory,
} from "../../types/ticket";

import type {
  TicketDetail as TicketDetailType,
  Agent,
  Department,
  TicketStatus as TicketStatusType,
  TicketPriority as TicketPriorityType,
  TicketCategory as TicketCategoryType,
} from "../../types/ticket";

interface TicketDetailProps {
  ticketId: string;
  role: string;
  onBack: () => void;
}

function TicketDetail({
  ticketId,
  role,
  onBack,
}: TicketDetailProps) {
  const [ticket, setTicket] = useState<TicketDetailType | null>(null);

  const [agents, setAgents] = useState<Agent[]>([]);
  const [departments, setDepartments] = useState<Department[]>([]);

  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");

  const [selectedAgentId, setSelectedAgentId] = useState("");
  const [selectedDepartmentId, setSelectedDepartmentId] = useState("");

  const [selectedCategory, setSelectedCategory] =
    useState<TicketCategoryType>(TicketCategory.General);

  const [selectedPriority, setSelectedPriority] =
    useState<TicketPriorityType>(TicketPriority.Medium);

  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");
  const [message, setMessage] = useState("");
  const [requestVersion, setRequestVersion] = useState(0);

  const isCustomer = role === "Customer";
  const isAgent = role === "SupportAgent";
  const isAdmin = role === "Admin";

  // Ticket details
  useEffect(() => {
    let cancelled = false;

    async function fetchTicket() {
      try {
        const response = await getTicketById(ticketId);

        if (cancelled) return;

        setTicket(response);
        setTitle(response.title);
        setDescription(response.description);
        setSelectedCategory(response.category);
        setSelectedPriority(response.priority);
        setError("");
      } catch (err) {
        if (cancelled) return;

        setTicket(null);
        setError(
          err instanceof Error
            ? err.message
            : "Ticket details could not be loaded."
        );
      } finally {
        if (!cancelled) {
          setLoading(false);
        }
      }
    }

    void fetchTicket();

    return () => {
      cancelled = true;
    };
  }, [ticketId, requestVersion]);

  // Admin assignment data
  useEffect(() => {
    if (!isAdmin) return;

    let cancelled = false;

    async function fetchAssignmentData() {
      try {
        const [agentResponse, departmentResponse] = await Promise.all([
          getAgents(),
          getDepartments(),
        ]);

        if (cancelled) return;

        setAgents(agentResponse);
        setDepartments(departmentResponse);
      } catch (err) {
        if (cancelled) return;

        setError(
          err instanceof Error
            ? err.message
            : "Assignment data could not be loaded."
        );
      }
    }

    void fetchAssignmentData();

    return () => {
      cancelled = true;
    };
  }, [isAdmin]);

  async function handleUpdateTicket() {
    setSaving(true);
    setError("");
    setMessage("");

    try {
      await updateTicket(ticketId, {
        title,
        description,
      });

      setMessage("Ticket updated successfully.");
      setRequestVersion((version) => version + 1);
    } catch (err) {
      setError(
        err instanceof Error ? err.message : "Ticket update failed."
      );
    } finally {
      setSaving(false);
    }
  }

  async function handleAssignTicket() {
    if (!selectedAgentId || !selectedDepartmentId) {
      setError("Please select an agent and department.");
      return;
    }

    setSaving(true);
    setError("");
    setMessage("");

    try {
      await assignTicket(ticketId, {
        agentId: selectedAgentId,
        departmentId: selectedDepartmentId,
      });

      setMessage("Ticket assigned successfully.");
      setRequestVersion((version) => version + 1);
    } catch (err) {
      setError(
        err instanceof Error ? err.message : "Ticket assignment failed."
      );
    } finally {
      setSaving(false);
    }
  }

  async function handleUpdateStatus(status: TicketStatusType) {
    setSaving(true);
    setError("");
    setMessage("");

    try {
      await updateTicketStatus(ticketId, { status });

      setMessage("Ticket status updated successfully.");
      setRequestVersion((version) => version + 1);
    } catch (err) {
      setError(
        err instanceof Error ? err.message : "Status update failed."
      );
    } finally {
      setSaving(false);
    }
  }

  async function handleAnalyzeTicket() {
    setSaving(true);
    setError("");
    setMessage("");

    try {
      await analyzeTicket(ticketId, {
        category: selectedCategory,
        priority: selectedPriority,
      });

      setMessage("Ticket analyzed successfully.");
      setRequestVersion((version) => version + 1);
    } catch (err) {
      setError(
        err instanceof Error ? err.message : "Ticket analysis failed."
      );
    } finally {
      setSaving(false);
    }
  }

function getStatusLabel(status: TicketStatusType): string {
  return Object.entries(TicketStatus)
    .find(([, value]) => value === status)?.[0] ?? "Unknown";
}

function getPriorityLabel(priority: TicketPriorityType): string {
  return Object.entries(TicketPriority)
    .find(([, value]) => value === priority)?.[0] ?? "Unknown";
}

function getCategoryLabel(category: TicketCategoryType): string {
  return Object.entries(TicketCategory)
    .find(([, value]) => value === category)?.[0] ?? "Unknown";
}

  if (loading) {
    return <p>Loading ticket details...</p>;
  }

  if (!ticket) {
    return (
      <section>
        <p role="alert">{error || "Ticket not found."}</p>

        <button type="button" onClick={onBack}>
          Back to Tickets
        </button>
      </section>
    );
  }

  const canAnalyze =
    isAgent &&
    (ticket.status === TicketStatus.Pending ||
      ticket.status === TicketStatus.Analyzing);

  return (
    <section>
      <button type="button" onClick={onBack}>
        Back to Tickets
      </button>

      <h2>Ticket Details</h2>

      {error && (
        <p role="alert" style={{ color: "red" }}>
          {error}
        </p>
      )}

      {message && (
        <p role="status" style={{ color: "green" }}>
          {message}
        </p>
      )}

      <div>
        <p><strong>Ticket ID:</strong> {ticket.id}</p>
        <p><strong>Status:</strong> {getStatusLabel(ticket.status)}</p>
        <p><strong>Priority:</strong> {getPriorityLabel(ticket.priority)}</p>
        <p><strong>Category:</strong> {getCategoryLabel(ticket.category)}</p>

        {isAdmin && (
  <p>
    <strong>Human Review:</strong>{" "}
    {ticket.requiresHumanReview
      ? "Requires Review"
      : "Not Required"}
  </p>
)}

<p><strong>Customer ID:</strong> {ticket.customerId}</p><p><strong>Customer ID:</strong> {ticket.customerId}</p>

        <p>
          <strong>Assigned Agent ID:</strong>{" "}
          {ticket.assignedAgentId ?? "Not assigned"}
        </p>

        <p>
          <strong>Department ID:</strong>{" "}
          {ticket.departmentId ?? "Not assigned"}
        </p>

        <p>
          <strong>Created At:</strong>{" "}
          {new Date(ticket.createdAtUtc).toLocaleString()}
        </p>

        <p>
          <strong>Updated At:</strong>{" "}
          {ticket.updatedAtUtc
            ? new Date(ticket.updatedAtUtc).toLocaleString()
            : "Not updated"}
        </p>

        <p>
          <strong>Resolved At:</strong>{" "}
          {ticket.resolvedAtUtc
            ? new Date(ticket.resolvedAtUtc).toLocaleString()
            : "Not resolved"}
        </p>
      </div>

      <hr />

      {isCustomer && (
        <div>
          <h3>Edit Ticket</h3>

          <label htmlFor="ticket-title">Title</label>
          <input
            id="ticket-title"
            type="text"
            maxLength={200}
            value={title}
            onChange={(event) => setTitle(event.target.value)}
          />

          <label htmlFor="ticket-description">Description</label>
          <textarea
            id="ticket-description"
            value={description}
            onChange={(event) => setDescription(event.target.value)}
            rows={5}
          />

          <button
            type="button"
            disabled={saving || !title.trim() || !description.trim()}
            onClick={() => void handleUpdateTicket()}
          >
            {saving ? "Saving..." : "Save Changes"}
          </button>
        </div>
      )}

      {isAgent && (
        <div>
          <h3>Agent Operations</h3>

          {canAnalyze && (
            <div>
              <h4>Analyze Ticket</h4>

              <label htmlFor="ticket-category">Category</label>
              <select
                id="ticket-category"
                value={selectedCategory}
                onChange={(event) =>
                  setSelectedCategory(
                    Number(event.target.value) as TicketCategoryType
                  )
                }
              >
                {Object.entries(TicketCategory)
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
                value={selectedPriority}
                onChange={(event) =>
                  setSelectedPriority(
                    Number(event.target.value) as TicketPriorityType
                  )
                }
              >
                {Object.entries(TicketPriority)
                  .filter(([key]) => Number.isNaN(Number(key)))
                  .map(([key, value]) => (
                    <option key={key} value={value}>
                      {key}
                    </option>
                  ))}
              </select>

              <button
                type="button"
                disabled={saving}
                onClick={() => void handleAnalyzeTicket()}
              >
                {saving ? "Saving..." : "Analyze Ticket"}
              </button>
            </div>
          )}

          {ticket.status === TicketStatus.Open && (
            <button
              type="button"
              disabled={saving}
              onClick={() => void handleUpdateStatus(TicketStatus.InProgress)}
            >
              Start Progress
            </button>
          )}

          {ticket.status === TicketStatus.InProgress && (
            <button
              type="button"
              disabled={saving}
              onClick={() => void handleUpdateStatus(TicketStatus.Resolved)}
            >
              Resolve Ticket
            </button>
          )}
        </div>
      )}

      {isAdmin && (
        <div>
          <h3>Assign Ticket</h3>

          <label htmlFor="assign-agent">Support Agent</label>
          <select
            id="assign-agent"
            value={selectedAgentId}
            onChange={(event) => setSelectedAgentId(event.target.value)}
          >
            <option value="">Select an agent</option>

            {agents.map((agent) => (
              <option key={agent.id} value={agent.id}>
                {agent.firstName} {agent.lastName} ({agent.email})
              </option>
            ))}
          </select>

          <label htmlFor="assign-department">Department</label>
          <select
            id="assign-department"
            value={selectedDepartmentId}
            onChange={(event) => setSelectedDepartmentId(event.target.value)}
          >
            <option value="">Select a department</option>

            {departments.map((department) => (
              <option key={department.id} value={department.id}>
                {department.name}
              </option>
            ))}
          </select>

          <button
            type="button"
            disabled={
              saving ||
              !selectedAgentId ||
              !selectedDepartmentId
            }
            onClick={() => void handleAssignTicket()}
          >
            {saving ? "Assigning..." : "Assign Ticket"}
          </button>
        </div>
      )}

      <button
        type="button"
        disabled={saving}
        onClick={() => setRequestVersion((version) => version + 1)}
      >
        Refresh Details
      </button>
    </section>
  );
}

export default TicketDetail;

