namespace HRKnowledgeBase.Options;

public sealed class OllamaOptions
{
    public const string SectionName = "Ollama";

    public string BaseUrl { get; set; } = "http://localhost:11434";
    public string EmbeddingModel { get; set; } = "all-minilm:l6-v2";
    public int TimeoutSeconds { get; set; } = 60;
    public int BatchSize { get; set; } = 32;
}
