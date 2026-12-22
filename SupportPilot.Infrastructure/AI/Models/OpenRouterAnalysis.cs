using System.Text.Json.Serialization;

namespace SupportPilot.Infrastructure.AI.Models;

public sealed class OpenRouterAnalysis
{
    [JsonPropertyName("category")]
    public string Category { get; set; } = string.Empty;

    [JsonPropertyName("priority")]
    public string Priority { get; set; } = string.Empty;

    [JsonPropertyName("departmentId")]
    public Guid DepartmentId { get; set; }

    [JsonPropertyName("confidence")]
    public double Confidence { get; set; }

    [JsonPropertyName("reason")]
    public string Reason { get; set; } = string.Empty;
}
