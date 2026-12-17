using System.ComponentModel.DataAnnotations;
using HRKnowledgeBase.Models.Enums;

namespace HRKnowledgeBase.Models.DTOs;

public sealed record AskQuestionRequest(
    [Required, MinLength(2), MaxLength(2000)] string Question,
    Guid? ConversationId = null);

public sealed record CitationDto(
    Guid DocumentId,
    string DocumentName,
    int PageNumberStart,
    int PageNumberEnd,
    string Excerpt,
    double Score);

public sealed record AskQuestionResponse(
    Guid ConversationId,
    Guid MessageId,
    string Answer,
    bool HasSufficientContext,
    IReadOnlyList<CitationDto> Citations,
    DateTime CreatedAtUtc);

public sealed record ConversationSummaryDto(
    Guid Id,
    string Title,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    int MessageCount);

public sealed record MessageDto(
    Guid Id,
    MessageRole Role,
    string Content,
    IReadOnlyList<CitationDto> Citations,
    DateTime CreatedAtUtc);

public sealed record ConversationDetailDto(
    Guid Id,
    string Title,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    IReadOnlyList<MessageDto> Messages);
