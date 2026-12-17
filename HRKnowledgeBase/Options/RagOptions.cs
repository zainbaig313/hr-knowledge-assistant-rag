namespace HRKnowledgeBase.Options;

public sealed class RagOptions
{
    public const string SectionName = "Rag";

    public int ChunkSize { get; set; } = 1000;
    public int ChunkOverlap { get; set; } = 200;
    public int TopK { get; set; } = 5;
    public float MinSimilarityThreshold { get; set; } = 0.30f;
    public int RrfK { get; set; } = 60;
}
