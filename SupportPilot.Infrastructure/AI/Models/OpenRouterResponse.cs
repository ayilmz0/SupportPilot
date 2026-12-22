using System.Text.Json.Serialization;

namespace SupportPilot.Infrastructure.AI.Models;

public sealed class OpenRouterResponse
{
    [JsonPropertyName("choices")]
    public List<OpenRouterChoice> Choices { get; set; } = [];
}

public sealed class OpenRouterChoice
{
    [JsonPropertyName("message")]
    public OpenRouterMessage? Message { get; set; }
}

public sealed class OpenRouterMessage
{
    [JsonPropertyName("content")]
    public string? Content { get; set; }
}
