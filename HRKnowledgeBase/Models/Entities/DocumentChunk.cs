namespace HRKnowledgeBase.Models.Entities;

public class DocumentChunk
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DocumentId { get; set; }
    public Guid CompanyId { get; set; }
    public int ChunkIndex { get; set; }
    public int PageNumberStart { get; set; }
    public int PageNumberEnd { get; set; }
    public string Content { get; set; } = string.Empty;
    public byte[] Embedding { get; set; } = Array.Empty<byte>();
    public int EmbeddingDimension { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Document Document { get; set; } = null!;
}
