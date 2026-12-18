namespace HRKnowledgeBase.Options;

public sealed class OpenRouterOptions
{
    public const string SectionName = "OpenRouter";

    public string BaseUrl { get; set; } = "https://openrouter.ai/api/v1";
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "recursive/nvidia/nemotron-3-ultra-550b-a55b:free";
    public double Temperature { get; set; } = 0.1;
    public int MaxTokens { get; set; } = 1024;
    public int TimeoutSeconds { get; set; } = 90;
    public bool EnableReasoning { get; set; } = true;
}
