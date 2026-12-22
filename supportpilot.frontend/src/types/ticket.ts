export const TicketStatus = {
  Pending: 1,
  Analyzing: 2,
  Open: 3,
  InProgress: 4,
  WaitingForCustomer: 5,
  Resolved: 6,
  Closed: 7,
} as const;

export type TicketStatus =
  (typeof TicketStatus)[keyof typeof TicketStatus];

export const TicketPriority = {
  Low: 1,
  Medium: 2,
  High: 3,
  Critical: 4,
} as const;

export type TicketPriority =
  (typeof TicketPriority)[keyof typeof TicketPriority];

export const TicketCategory = {
  General: 1,
  Technical: 2,
  Billing: 3,
  Account: 4,
  Other: 5,
} as const;

export type TicketCategory =
  (typeof TicketCategory)[keyof typeof TicketCategory];

export interface Ticket {
  id: string;
  title: string;
  status: TicketStatus;
  priority: TicketPriority;
  category: TicketCategory;
  customerId: string;
  assignedAgentId: string | null;
  departmentId: string | null;
  createdAtUtc: string;
  requiresHumanReview?: boolean;
}

export interface TicketDetail extends Ticket {
  description: string;
  updatedAtUtc: string | null;
  resolvedAtUtc: string | null;
}

export interface PagedResponse<T> {
  items: T[];
  currentPage: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasPreviousPage: boolean;
  hasNextPage: boolean;
}

export interface CreateTicketRequest {
  title: string;
  description: string;
}

export interface UpdateTicketRequest {
  title: string;
  description: string;
}

export interface AssignTicketRequest {
  agentId: string;
  departmentId: string;
}

export interface UpdateTicketStatusRequest {
  status: TicketStatus;
}

export interface AnalyzeTicketRequest {
  category: TicketCategory;
  priority: TicketPriority;
}

export interface TicketFilters {
  page?: number;
  pageSize?: number;
  status?: TicketStatus;
  priority?: TicketPriority;
  category?: TicketCategory;
  searchTerm?: string;
  requiresHumanReview?: boolean;
}

export interface Agent {
  id: string;
  firstName: string;
  lastName: string;
  email: string;
}

export interface Department {
  id: string;
  name: string;
  description: string;
  createdAtUtc: string;
}

