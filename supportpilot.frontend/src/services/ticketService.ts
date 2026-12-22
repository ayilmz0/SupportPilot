import { apiRequest } from "./apiClient";

import type {
  Ticket,
  TicketDetail,
  PagedResponse,
  CreateTicketRequest,
  UpdateTicketRequest,
  AssignTicketRequest,
  UpdateTicketStatusRequest,
  AnalyzeTicketRequest,
  TicketFilters,
  Agent,
  Department,
} from "../types/ticket";

async function handleResponse<T>(response: Response): Promise<T> {
  if (!response.ok) {
    const errorBody = await response.json().catch(() => null);

    throw new Error(
      errorBody?.error ??
        errorBody?.detail ??
        errorBody?.title ??
        `Request failed with status ${response.status}`
    );
  }

  return response.json() as Promise<T>;
}

function buildQueryString(filters: TicketFilters): string {
  const params = new URLSearchParams();

  if (filters.page !== undefined) {
    params.set("page", String(filters.page));
  }

  if (filters.pageSize !== undefined) {
    params.set("pageSize", String(filters.pageSize));
  }

  if (filters.status !== undefined) {
    params.set("status", String(filters.status));
  }

  if (filters.priority !== undefined) {
    params.set("priority", String(filters.priority));
  }

  if (filters.category !== undefined) {
    params.set("category", String(filters.category));
  }

  if (filters.searchTerm?.trim()) {
    params.set("searchTerm", filters.searchTerm.trim());
  }

  if (filters.requiresHumanReview !== undefined) {
    params.set(
      "requiresHumanReview",
      String(filters.requiresHumanReview)
    );
  }

  const query = params.toString();

  return query ? `?${query}` : "";
}

// TICKET OPERATIONS

export async function getTickets(
  filters: TicketFilters = {}
): Promise<PagedResponse<Ticket>> {
  const query = buildQueryString({
    page: 1,
    pageSize: 10,
    ...filters,
  });

  const response = await apiRequest(`/Tickets${query}`, {
    method: "GET",
  });

  return handleResponse<PagedResponse<Ticket>>(response);
}

export async function getTicketById(
  ticketId: string
): Promise<TicketDetail> {
  const response = await apiRequest(`/Tickets/${ticketId}`, {
    method: "GET",
  });

  return handleResponse<TicketDetail>(response);
}

export async function createTicket(
  request: CreateTicketRequest
): Promise<{ id: string }> {
  const response = await apiRequest("/Tickets", {
    method: "POST",
    headers: {
      "Content-Type": "application/json",
    },
    body: JSON.stringify(request),
  });

  return handleResponse<{ id: string }>(response);
}

export async function updateTicket(
  ticketId: string,
  request: UpdateTicketRequest
): Promise<{ message: string }> {
  const response = await apiRequest(`/Tickets/${ticketId}`, {
    method: "PUT",
    headers: {
      "Content-Type": "application/json",
    },
    body: JSON.stringify(request),
  });

  return handleResponse<{ message: string }>(response);
}

export async function assignTicket(
  ticketId: string,
  request: AssignTicketRequest
): Promise<{ message: string }> {
  const response = await apiRequest(`/Tickets/${ticketId}/assign`, {
    method: "POST",
    headers: {
      "Content-Type": "application/json",
    },
    body: JSON.stringify(request),
  });

  return handleResponse<{ message: string }>(response);
}

export async function updateTicketStatus(
  ticketId: string,
  request: UpdateTicketStatusRequest
): Promise<{ message: string }> {
  const response = await apiRequest(`/Tickets/${ticketId}/status`, {
    method: "PUT",
    headers: {
      "Content-Type": "application/json",
    },
    body: JSON.stringify(request),
  });

  return handleResponse<{ message: string }>(response);
}

export async function analyzeTicket(
  ticketId: string,
  request: AnalyzeTicketRequest
): Promise<{ message: string }> {
  const response = await apiRequest(`/Tickets/${ticketId}/analyze`, {
    method: "PUT",
    headers: {
      "Content-Type": "application/json",
    },
    body: JSON.stringify(request),
  });

  return handleResponse<{ message: string }>(response);
}

// AGENT OPERATIONS

export async function getAgents(): Promise<Agent[]> {
  const response = await apiRequest("/Agents", {
    method: "GET",
  });

  return handleResponse<Agent[]>(response);
}

// DEPARTMENT OPERATIONS

export async function getDepartments(): Promise<Department[]> {
  const response = await apiRequest("/Departments", {
    method: "GET",
  });

  return handleResponse<Department[]>(response);
}

