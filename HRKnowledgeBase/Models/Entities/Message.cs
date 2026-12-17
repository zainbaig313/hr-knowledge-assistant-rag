using HRKnowledgeBase.Models.Enums;

namespace HRKnowledgeBase.Models.Entities;

public class Message
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ConversationId { get; set; }
    public Guid CompanyId { get; set; }
    public MessageRole Role { get; set; }
    public string Content { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Conversation Conversation { get; set; } = null!;
    public ICollection<MessageCitation> Citations { get; set; } = new List<MessageCitation>();
}
