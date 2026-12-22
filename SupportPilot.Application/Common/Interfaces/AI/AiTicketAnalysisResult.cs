using SupportPilot.Core.Enums;

namespace SupportPilot.Application.Common.Interfaces.AI;

public sealed record AiTicketAnalysisResult(
    TicketCategory Category,
    TicketPriority Priority,
    Guid DepartmentId,
    double Confidence,
    string Reason
);
