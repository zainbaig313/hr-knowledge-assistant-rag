namespace HRKnowledgeBase.Models.Entities;

public class MessageCitation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MessageId { get; set; }
    public Guid DocumentId { get; set; }
    public string DocumentName { get; set; } = string.Empty;
    public int PageNumberStart { get; set; }
    public int PageNumberEnd { get; set; }
    public string Excerpt { get; set; } = string.Empty;
    public double Score { get; set; }

    public Message Message { get; set; } = null!;
}
