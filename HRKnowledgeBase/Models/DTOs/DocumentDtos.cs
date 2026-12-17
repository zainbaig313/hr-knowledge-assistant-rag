using HRKnowledgeBase.Models.Enums;

namespace HRKnowledgeBase.Models.DTOs;

public sealed record DocumentResponse(
    Guid Id,
    Guid CompanyId,
    string OriginalFileName,
    long FileSizeBytes,
    int PageCount,
    DocumentStatus Status,
    string? StatusMessage,
    IReadOnlyList<string> Warnings,
    DateTime CreatedAtUtc,
    DateTime? ProcessedAtUtc);

public sealed record DocumentStatusResponse(
    Guid Id,
    DocumentStatus Status,
    string? StatusMessage,
    IReadOnlyList<string> Warnings,
    int PageCount,
    int ChunkCount,
    DateTime? ProcessedAtUtc);

public sealed record DocumentUploadResponse(
    Guid Id,
    string OriginalFileName,
    DocumentStatus Status,
    string Message);
