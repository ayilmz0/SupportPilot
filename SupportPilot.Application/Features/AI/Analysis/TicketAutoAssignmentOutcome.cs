namespace SupportPilot.Application.Features.AI.Analysis;

public enum TicketAutoAssignmentStatus
{
    Assigned,
    NeedsHumanReview,
    Skipped
}

public sealed record TicketAutoAssignmentOutcome(
    TicketAutoAssignmentStatus Status,
    string Message,
    double? Confidence = null,
    Guid? DepartmentId = null,
    Guid? AgentId = null
);
