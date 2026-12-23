import { useState } from "react";

import { createTicket } from "../../services/ticketService";

interface CreateTicketFormProps {
  onCreated: (ticketId: string) => void;
  onCancel: () => void;
}

function CreateTicketForm({
  onCreated,
  onCancel,
}: CreateTicketFormProps) {
  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");

  async function handleSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();

    if (!title.trim()) {
      setError("Ticket title is required.");
      return;
    }

    if (title.trim().length > 200) {
      setError("Ticket title cannot exceed 200 characters.");
      return;
    }

    if (!description.trim()) {
      setError("Ticket description is required.");
      return;
    }

    setLoading(true);
    setError("");

    try {
      const response = await createTicket({
        title: title.trim(),
        description: description.trim(),
      });

      onCreated(response.id);
    } catch (err) {
      setError(
        err instanceof Error
          ? err.message
          : "Ticket could not be created."
      );
    } finally {
      setLoading(false);
    }
  }

  return (
    <section className="create-ticket-page">
      <button
        className="back-button"
        type="button"
        onClick={onCancel}
        disabled={loading}
      >
        <span aria-hidden="true">←</span>
        Back to Tickets
      </button>

      <div className="create-ticket-layout">
        <div className="create-ticket-intro">
          <span className="eyebrow">SUPPORT CENTER</span>
          <h2>How can we help you?</h2>
          <p>
            Tell us what's happening. Our support team will review your
            request and help you find a solution.
          </p>

          <div className="create-ticket-benefits">
            <div className="create-benefit">
              <span className="create-benefit-icon">✦</span>
              <div>
                <strong>Smart ticket analysis</strong>
                <span>Your request can be analyzed automatically.</span>
              </div>
            </div>

            <div className="create-benefit">
              <span className="create-benefit-icon">↗</span>
              <div>
                <strong>Real-time updates</strong>
                <span>Follow your ticket as it progresses.</span>
              </div>
            </div>

            <div className="create-benefit">
              <span className="create-benefit-icon">✓</span>
              <div>
                <strong>Dedicated support</strong>
                <span>Our team is here to help you.</span>
              </div>
            </div>
          </div>
        </div>

        <div className="create-ticket-card glass-panel">
          <div className="create-ticket-card-heading">
            <div>
              <span className="eyebrow">NEW REQUEST</span>
              <h3>Create a ticket</h3>
              <p>Complete the fields below to submit your request.</p>
            </div>

            <div className="create-ticket-icon">✎</div>
          </div>

          {error && (
            <div className="alert alert-error" role="alert">
              {error}
            </div>
          )}

          <form className="create-ticket-form" onSubmit={handleSubmit}>
            <div className="create-ticket-field">
              <div className="create-field-heading">
                <label htmlFor="new-ticket-title">Ticket title</label>
                <span className="required-label">Required</span>
              </div>

              <input
                id="new-ticket-title"
                type="text"
                maxLength={200}
                value={title}
                onChange={(event) => setTitle(event.target.value)}
                placeholder="e.g. Unable to access my account"
                required
                disabled={loading}
              />

              <div className="character-counter">
                <span>Keep it short and descriptive.</span>
                <span>{title.length}/200</span>
              </div>
            </div>

            <div className="create-ticket-field">
              <div className="create-field-heading">
                <label htmlFor="new-ticket-description">Description</label>
                <span className="required-label">Required</span>
              </div>

              <textarea
                id="new-ticket-description"
                value={description}
                onChange={(event) => setDescription(event.target.value)}
                placeholder="Describe the issue you're experiencing. Include any relevant details that could help our support team..."
                rows={7}
                required
                disabled={loading}
              />

              <span className="field-helper">
                Please provide enough detail to help us understand your issue.
              </span>
            </div>

            <div className="create-ticket-form-footer">
              <span className="secure-note">
                <span aria-hidden="true">●</span>
                Your request is securely submitted.
              </span>

              <div className="create-ticket-actions">
                <button
                  className="button button-secondary"
                  type="button"
                  onClick={onCancel}
                  disabled={loading}
                >
                  Cancel
                </button>

                <button
                  className="button button-primary"
                  type="submit"
                  disabled={
                    loading ||
                    !title.trim() ||
                    !description.trim()
                  }
                >
                  {loading ? "Creating..." : "Create Ticket"}
                  {!loading && <span aria-hidden="true"> →</span>}
                </button>
              </div>
            </div>
          </form>
        </div>
      </div>
    </section>
  );
}

export default CreateTicketForm;

