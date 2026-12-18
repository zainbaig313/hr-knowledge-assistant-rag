using System.Text.Json;
using Hangfire;
using HRKnowledgeBase.Data;
using HRKnowledgeBase.Models.DTOs;
using HRKnowledgeBase.Models.Entities;
using HRKnowledgeBase.Models.Enums;
using HRKnowledgeBase.Services.Retrieval;
using HRKnowledgeBase.Storage;
using HRKnowledgeBase.Validators;
using Microsoft.EntityFrameworkCore;

namespace HRKnowledgeBase.Services.Documents;

public sealed class DocumentService
{
    private readonly ApplicationDbContext _db;
    private readonly PdfFileValidator _validator;
    private readonly LocalPdfStorageService _storage;
    private readonly SqliteVectorAndFtsStore _vectorAndFtsStore;
    private readonly IBackgroundJobClient _backgroundJobs;
    private readonly ILogger<DocumentService> _logger;

    public DocumentService(
        ApplicationDbContext db,
        PdfFileValidator validator,
        LocalPdfStorageService storage,
        SqliteVectorAndFtsStore vectorAndFtsStore,
        IBackgroundJobClient backgroundJobs,
        ILogger<DocumentService> logger)
    {
        _db = db;
        _validator = validator;
        _storage = storage;
        _vectorAndFtsStore = vectorAndFtsStore;
        _backgroundJobs = backgroundJobs;
        _logger = logger;
    }

    public async Task<DocumentUploadResponse> UploadAsync(
        Guid companyId,
        Guid userId,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        string sha256 = await _validator.ValidateAndComputeHashAsync(file, cancellationToken);

        bool duplicateExists = await _db.Documents
            .AnyAsync(d => d.CompanyId == companyId && d.ContentHashSha256 == sha256, cancellationToken);
        if (duplicateExists)
            throw new ArgumentException("This PDF has already been uploaded for your company.");

        string safeOriginalName = Path.GetFileName(file.FileName);
        var (storedFileName, storagePath) = await _storage.SaveAsync(companyId, file, cancellationToken);

        var document = new Document
        {
            CompanyId = companyId,
            UploadedByUserId = userId,
            OriginalFileName = safeOriginalName,
            StoredFileName = storedFileName,
            StoragePath = storagePath,
            ContentHashSha256 = sha256,
            FileSizeBytes = file.Length,
            Status = DocumentStatus.Uploaded,
            StatusMessage = "Queued for background processing."
        };

        _db.Documents.Add(document);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "PDF uploaded: DocumentId={DocumentId}, CompanyId={CompanyId}, UserId={UserId}, FileName={FileName}, SizeBytes={SizeBytes}, Sha256Prefix={ShaPrefix}",
            document.Id, companyId, userId, safeOriginalName, file.Length, sha256[..12]);

        _backgroundJobs.Enqueue<PdfIngestionJob>(job =>
            job.ProcessDocumentAsync(document.Id, companyId, CancellationToken.None));

        return new DocumentUploadResponse(
            document.Id,
            document.OriginalFileName,
            document.Status,
            "PDF uploaded and queued for processing.");
    }

    public async Task<IReadOnlyList<DocumentResponse>> ListAsync(
        Guid companyId,
        CancellationToken cancellationToken)
    {
        var docs = await _db.Documents
            .AsNoTracking()
            .Where(d => d.CompanyId == companyId)
            .OrderByDescending(d => d.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        return docs.Select(ToDto).ToList();
    }

    public async Task<DocumentResponse> GetByIdAsync(
        Guid companyId,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        var doc = await _db.Documents
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == documentId && d.CompanyId == companyId, cancellationToken)
            ?? throw new KeyNotFoundException("Document not found.");

        return ToDto(doc);
    }

    public async Task<DocumentStatusResponse> GetStatusAsync(
        Guid companyId,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        var doc = await _db.Documents
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == documentId && d.CompanyId == companyId, cancellationToken)
            ?? throw new KeyNotFoundException("Document not found.");

        int chunkCount = await _db.DocumentChunks
            .CountAsync(c => c.CompanyId == companyId && c.DocumentId == documentId, cancellationToken);

        return new DocumentStatusResponse(
            doc.Id,
            doc.Status,
            doc.StatusMessage,
            ParseWarnings(doc.WarningsJson),
            doc.PageCount,
            chunkCount,
            doc.ProcessedAtUtc);
    }

    public async Task DeleteAsync(
        Guid companyId,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        var doc = await _db.Documents
            .FirstOrDefaultAsync(d => d.Id == documentId && d.CompanyId == companyId, cancellationToken)
            ?? throw new KeyNotFoundException("Document not found.");

        await _vectorAndFtsStore.DeleteDocumentChunksAsync(companyId, documentId, cancellationToken);
        _db.Documents.Remove(doc);
        await _db.SaveChangesAsync(cancellationToken);

        _storage.DeleteIfExists(doc.StoragePath);
    }

    private static DocumentResponse ToDto(Document doc) =>
        new(
            doc.Id,
            doc.CompanyId,
            doc.OriginalFileName,
            doc.FileSizeBytes,
            doc.PageCount,
            doc.Status,
            doc.StatusMessage,
            ParseWarnings(doc.WarningsJson),
            doc.CreatedAtUtc,
            doc.ProcessedAtUtc);

    private static IReadOnlyList<string> ParseWarnings(string? warningsJson)
    {
        if (string.IsNullOrWhiteSpace(warningsJson))
            return [];
        return JsonSerializer.Deserialize<List<string>>(warningsJson) ?? [];
    }
}
