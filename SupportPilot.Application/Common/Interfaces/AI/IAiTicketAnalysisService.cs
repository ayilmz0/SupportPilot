namespace SupportPilot.Application.Common.Interfaces.AI;

public interface IAiTicketAnalysisService
{
    Task<AiTicketAnalysisResult> AnalyzeAsync(
        string title,
        string description,
        IReadOnlyCollection<AiDepartmentOption> departments,
        CancellationToken cancellationToken = default);
}
