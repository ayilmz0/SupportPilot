namespace SupportPilot.Infrastructure.AI;

public sealed class OpenRouterSettings
{
    public const string SectionName = "OpenRouter";

    public string ApiKey { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public string BaseUrl { get; set; } =
        "https://openrouter.ai/api/v1/";

    public double MinimumConfidence { get; set; } = 0.75;

    public int TimeoutSeconds { get; set; } = 60;
}
