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
    <section>
      <h2>Create New Ticket</h2>

      {error && (
        <p role="alert" style={{ color: "red" }}>
          {error}
        </p>
      )}

      <form onSubmit={handleSubmit}>
        <div>
          <label htmlFor="new-ticket-title">Title</label>

          <input
            id="new-ticket-title"
            type="text"
            maxLength={200}
            value={title}
            onChange={(event) => setTitle(event.target.value)}
            placeholder="Enter ticket title"
            required
          />

          <small>{title.length}/200</small>
        </div>

        <div>
          <label htmlFor="new-ticket-description">Description</label>

          <textarea
            id="new-ticket-description"
            value={description}
            onChange={(event) => setDescription(event.target.value)}
            placeholder="Describe your problem..."
            rows={6}
            required
          />
        </div>

        <button
          type="submit"
          disabled={
            loading ||
            !title.trim() ||
            !description.trim()
          }
        >
          {loading ? "Creating..." : "Create Ticket"}
        </button>

        <button
          type="button"
          onClick={onCancel}
          disabled={loading}
        >
          Cancel
        </button>
      </form>
    </section>
  );
}

export default CreateTicketForm;

