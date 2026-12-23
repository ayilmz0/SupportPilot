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

function TicketDetail({ ticketId, role, onBack }: TicketDetailProps) {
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

  useEffect(() => {
    let cancelled = false;

    async function fetchTicket() {
      setLoading(true);

      try {
        const response = await getTicketById(ticketId);

        if (cancelled) return;

        setTicket(response);
        setTitle(response.title);
        setDescription(response.description);
        setSelectedCategory(response.category);
        setSelectedPriority(response.priority);
        setSelectedAgentId(response.assignedAgentId ?? "");
        setSelectedDepartmentId(response.departmentId ?? "");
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
        if (!cancelled) setLoading(false);
      }
    }

    void fetchTicket();

    return () => {
      cancelled = true;
    };
  }, [ticketId, requestVersion]);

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
        title: title.trim(),
        description: description.trim(),
      });

      setMessage("Ticket updated successfully.");
      setRequestVersion((version) => version + 1);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Ticket update failed.");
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
      setError(err instanceof Error ? err.message : "Status update failed.");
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
      setError(err instanceof Error ? err.message : "Ticket analysis failed.");
    } finally {
      setSaving(false);
    }
  }

  function getStatusLabel(status: TicketStatusType): string {
    return (
      Object.entries(TicketStatus).find(([, value]) => value === status)?.[0] ??
      "Unknown"
    );
  }

  function getPriorityLabel(priority: TicketPriorityType): string {
    return (
      Object.entries(TicketPriority).find(([, value]) => value === priority)?.[0] ??
      "Unknown"
    );
  }

  function getCategoryLabel(category: TicketCategoryType): string {
    return (
      Object.entries(TicketCategory).find(([, value]) => value === category)?.[0] ??
      "Unknown"
    );
  }

  function getStatusClass(status: TicketStatusType): string {
    const label = getStatusLabel(status).toLowerCase();

    if (label === "pending") return "status-badge status-pending";
    if (label === "analyzing") return "status-badge status-progress";
    if (label === "open") return "status-badge status-open";
    if (label === "inprogress") return "status-badge status-progress";
    if (label === "resolved") return "status-badge status-resolved";
    if (label === "closed") return "status-badge status-closed";

    return "status-badge";
  }

  function getPriorityClass(priority: TicketPriorityType): string {
    const label = getPriorityLabel(priority).toLowerCase();

    if (label === "low") return "priority-badge priority-low";
    if (label === "medium") return "priority-badge priority-medium";
    if (label === "high") return "priority-badge priority-high";
    if (label === "critical") return "priority-badge priority-critical";

    return "priority-badge";
  }

  function formatDate(value?: string | null): string {
    return value ? new Date(value).toLocaleString() : "—";
  }

  if (loading) {
    return (
      <section className="ticket-detail-state">
        <div className="loading-spinner" />
        <p>Loading ticket details...</p>
      </section>
    );
  }

  if (!ticket) {
    return (
      <section className="ticket-detail-state glass-panel">
        <div className="empty-state-icon">!</div>
        <h3>Ticket not found</h3>
        <p>{error || "The requested ticket could not be found."}</p>
        <button className="button button-secondary" type="button" onClick={onBack}>
          ← Back to Tickets
        </button>
      </section>
    );
  }

  const canAnalyze =
    isAgent &&
    (ticket.status === TicketStatus.Pending ||
      ticket.status === TicketStatus.Analyzing);

  return (
    <section className="ticket-detail ticket-detail-redesign">
      <div className="ticket-detail-toolbar">
        <button className="back-button" type="button" onClick={onBack}>
          <span aria-hidden="true">←</span>
          Back to Tickets
        </button>
        <span className="ticket-detail-toolbar-label">
          SUPPORT WORKSPACE / TICKET
        </span>
      </div>

      <header className="ticket-detail-hero glass-panel">
        <div className="ticket-detail-hero-content">
          <div className="ticket-detail-heading-copy">
            <span className="eyebrow">TICKET OVERVIEW</span>
            <h2>{ticket.title}</h2>
            <span className="ticket-detail-id">Ticket ID: {ticket.id}</span>
          </div>

          <div className="ticket-detail-hero-status">
            <span className={getStatusClass(ticket.status)}>
              {getStatusLabel(ticket.status)}
            </span>
            <span className={getPriorityClass(ticket.priority)}>
              {getPriorityLabel(ticket.priority)} Priority
            </span>
          </div>
        </div>

        <div className="ticket-detail-hero-meta">
          <span>
            <small>Category</small>
            <strong>{getCategoryLabel(ticket.category)}</strong>
          </span>

          <span>
            <small>Created</small>
            <strong>{formatDate(ticket.createdAtUtc)}</strong>
          </span>

          {isAdmin && (
            <span>
              <small>Review status</small>
              <strong className={ticket.requiresHumanReview ? "summary-warning" : "summary-success"}>
                {ticket.requiresHumanReview
                  ? "Human review required"
                  : "No review required"}
              </strong>
            </span>
          )}
        </div>
      </header>

      {error && (
        <div className="alert alert-error ticket-detail-alert" role="alert">
          {error}
        </div>
      )}

      {message && (
        <div className="alert alert-success ticket-detail-alert" role="status">
          {message}
        </div>
      )}

      <div className="ticket-detail-layout">
        <main className="ticket-detail-main">
          <section className="detail-card glass-panel">
            <div className="detail-card-heading">
              <div>
                <span className="eyebrow">REQUEST INFORMATION</span>
                <h3>Ticket information</h3>
                <p>Details provided with this support request.</p>
              </div>
              <span className="detail-heading-icon" aria-hidden="true">▤</span>
            </div>

            <div className="ticket-description-block">
              <span className="detail-label">Description</span>
              <p>{ticket.description || "No description provided."}</p>
            </div>

            <div className="detail-information-grid">
              <div className="detail-information-item">
                <span className="detail-label">Customer ID</span>
                <strong>{ticket.customerId}</strong>
              </div>

              <div className="detail-information-item">
                <span className="detail-label">Assigned Agent ID</span>
                <strong>{ticket.assignedAgentId ?? "Not assigned"}</strong>
              </div>

              <div className="detail-information-item">
                <span className="detail-label">Department ID</span>
                <strong>{ticket.departmentId ?? "Not assigned"}</strong>
              </div>

              <div className="detail-information-item">
                <span className="detail-label">Created At</span>
                <strong>{formatDate(ticket.createdAtUtc)}</strong>
              </div>

              <div className="detail-information-item">
                <span className="detail-label">Updated At</span>
                <strong>{formatDate(ticket.updatedAtUtc)}</strong>
              </div>

              <div className="detail-information-item">
                <span className="detail-label">Resolved At</span>
                <strong>{formatDate(ticket.resolvedAtUtc)}</strong>
              </div>
            </div>
          </section>

          {isCustomer && (
            <section className="detail-card glass-panel">
              <div className="detail-card-heading">
                <div>
                  <span className="eyebrow">REQUEST MANAGEMENT</span>
                  <h3>Edit ticket</h3>
                  <p>Update the title or description of your request.</p>
                </div>
                <span className="detail-heading-icon" aria-hidden="true">✎</span>
              </div>

              <div className="detail-form">
                <div className="detail-form-field">
                  <label htmlFor="ticket-title">Title</label>
                  <input
                    id="ticket-title"
                    type="text"
                    maxLength={200}
                    value={title}
                    onChange={(event) => setTitle(event.target.value)}
                  />
                  <span className="field-hint">Maximum 200 characters.</span>
                </div>

                <div className="detail-form-field">
                  <label htmlFor="ticket-description">Description</label>
                  <textarea
                    id="ticket-description"
                    value={description}
                    onChange={(event) => setDescription(event.target.value)}
                    rows={5}
                  />
                </div>

                <div className="detail-form-actions">
                  <button
                    className="button button-primary"
                    type="button"
                    disabled={saving || !title.trim() || !description.trim()}
                    onClick={() => void handleUpdateTicket()}
                  >
                    {saving ? "Saving..." : "Save Changes"}
                  </button>
                </div>
              </div>
            </section>
          )}

          {isAgent && (
            <section className="detail-card glass-panel">
              <div className="detail-card-heading">
                <div>
                  <span className="eyebrow">AGENT WORKSPACE</span>
                  <h3>Agent operations</h3>
                  <p>Analyze the request and update its progress.</p>
                </div>
                <span className="detail-heading-icon" aria-hidden="true">⚙</span>
              </div>

              {canAnalyze && (
                <div className="agent-analysis-panel">
                  <div className="agent-panel-title">
                    <div>
                      <h4>Analyze ticket</h4>
                      <p>Select the category and priority before analysis.</p>
                    </div>
                    <span className="ai-indicator">AI ANALYSIS</span>
                  </div>

                  <div className="detail-form-row">
                    <div className="detail-form-field">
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
                            <option key={key} value={value}>{key}</option>
                          ))}
                      </select>
                    </div>

                    <div className="detail-form-field">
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
                            <option key={key} value={value}>{key}</option>
                          ))}
                      </select>
                    </div>
                  </div>

                  <button
                    className="button button-primary"
                    type="button"
                    disabled={saving}
                    onClick={() => void handleAnalyzeTicket()}
                  >
                    {saving ? "Analyzing..." : "Run AI Analysis"}
                  </button>
                </div>
              )}

              <div className="agent-status-actions">
                <div>
                  <h4>Update ticket status</h4>
                  <p>Move the ticket to its next available stage.</p>
                </div>

                {ticket.status === TicketStatus.Open && (
                  <button
                    className="button button-primary"
                    type="button"
                    disabled={saving}
                    onClick={() =>
                      void handleUpdateStatus(TicketStatus.InProgress)
                    }
                  >
                    {saving ? "Updating..." : "Start Progress →"}
                  </button>
                )}

                {ticket.status === TicketStatus.InProgress && (
                  <button
                    className="button button-primary"
                    type="button"
                    disabled={saving}
                    onClick={() =>
                      void handleUpdateStatus(TicketStatus.Resolved)
                    }
                  >
                    {saving ? "Updating..." : "✓ Resolve Ticket"}
                  </button>
                )}

                {ticket.status !== TicketStatus.Open &&
                  ticket.status !== TicketStatus.InProgress && (
                    <p className="action-hint">
                      No status transition is currently available for this ticket.
                    </p>
                  )}
              </div>
            </section>
          )}

          {isAdmin && (
            <section className="detail-card glass-panel admin-assignment-card">
              <div className="detail-card-heading">
                <div>
                  <span className="eyebrow">ADMINISTRATION</span>
                  <h3>Assign ticket</h3>
                  <p>Choose the responsible support agent and department.</p>
                </div>
                <span className="detail-heading-icon" aria-hidden="true">♙</span>
              </div>

              <div className="admin-assignment-form">
                <div className="detail-form-field">
                  <label htmlFor="assign-agent">Support agent</label>
                  <select
                    id="assign-agent"
                    value={selectedAgentId}
                    onChange={(event) => setSelectedAgentId(event.target.value)}
                    disabled={saving || agents.length === 0}
                  >
                    <option value="">Select a support agent</option>
                    {agents.map((agent) => (
                      <option key={agent.id} value={agent.id}>
                        {agent.firstName} {agent.lastName} ({agent.email})
                      </option>
                    ))}
                  </select>
                  <span className="field-hint">
                    {agents.length === 0
                      ? "No agents are currently available."
                      : "Select the agent who will handle this ticket."}
                  </span>
                </div>

                <div className="detail-form-field">
                  <label htmlFor="assign-department">Department</label>
                  <select
                    id="assign-department"
                    value={selectedDepartmentId}
                    onChange={(event) =>
                      setSelectedDepartmentId(event.target.value)
                    }
                    disabled={saving || departments.length === 0}
                  >
                    <option value="">Select a department</option>
                    {departments.map((department) => (
                      <option key={department.id} value={department.id}>
                        {department.name}
                      </option>
                    ))}
                  </select>
                  <span className="field-hint">
                    {departments.length === 0
                      ? "No departments are currently available."
                      : "Choose the department responsible for the request."}
                  </span>
                </div>

                <div className="admin-assignment-footer">
                  <span className="field-hint">
                    Both fields are required to assign this ticket.
                  </span>
                  <button
                    className="button button-primary"
                    type="button"
                    disabled={
                      saving || !selectedAgentId || !selectedDepartmentId
                    }
                    onClick={() => void handleAssignTicket()}
                  >
                    {saving ? "Assigning..." : "Assign Ticket"}
                  </button>
                </div>
              </div>
            </section>
          )}
        </main>

        <aside className="ticket-detail-sidebar">
          <section className="detail-card glass-panel ticket-summary-card">
            <span className="eyebrow">AT A GLANCE</span>
            <h3>Ticket summary</h3>

            <div className="summary-row">
              <span>Status</span>
              <span className={getStatusClass(ticket.status)}>
                {getStatusLabel(ticket.status)}
              </span>
            </div>

            <div className="summary-row">
              <span>Priority</span>
              <span className={getPriorityClass(ticket.priority)}>
                {getPriorityLabel(ticket.priority)}
              </span>
            </div>

            <div className="summary-row">
              <span>Category</span>
              <strong>{getCategoryLabel(ticket.category)}</strong>
            </div>

            <div className="summary-row">
              <span>Assigned</span>
              <strong>{ticket.assignedAgentId ? "Yes" : "No"}</strong>
            </div>

            {isAdmin && (
              <div className="summary-row">
                <span>Human review</span>
                <strong
                  className={
                    ticket.requiresHumanReview
                      ? "summary-warning"
                      : "summary-success"
                  }
                >
                  {ticket.requiresHumanReview ? "Required" : "Not required"}
                </strong>
              </div>
            )}
          </section>

          <section className="detail-card glass-panel ticket-controls-card">
            <span className="eyebrow">QUICK ACTIONS</span>
            <h3>Ticket controls</h3>

            <button
              className="button button-secondary detail-refresh-button"
              type="button"
              disabled={saving}
              onClick={() =>
                setRequestVersion((version) => version + 1)
              }
            >
              ↻ Refresh details
            </button>

            <button
              className="button button-secondary detail-refresh-button"
              type="button"
              onClick={onBack}
            >
              ← Back to tickets
            </button>
          </section>
        </aside>
      </div>
    </section>
  );
}

export default TicketDetail;

