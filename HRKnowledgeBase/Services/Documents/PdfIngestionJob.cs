using System.Text.Json;
using HRKnowledgeBase.Data;
using HRKnowledgeBase.Models.Entities;
using HRKnowledgeBase.Models.Enums;
using HRKnowledgeBase.Services.Embeddings;
using HRKnowledgeBase.Services.Retrieval;
using Microsoft.EntityFrameworkCore;

namespace HRKnowledgeBase.Services.Documents;

public sealed class PdfIngestionJob
{
    private readonly ApplicationDbContext _db;
    private readonly PdfTextExtractor _extractor;
    private readonly TextChunker _chunker;
    private readonly EmbeddingService _embeddingService;
    private readonly SqliteVectorAndFtsStore _vectorAndFtsStore;
    private readonly ILogger<PdfIngestionJob> _logger;

    public PdfIngestionJob(
        ApplicationDbContext db,
        PdfTextExtractor extractor,
        TextChunker chunker,
        EmbeddingService embeddingService,
        SqliteVectorAndFtsStore vectorAndFtsStore,
        ILogger<PdfIngestionJob> logger)
    {
        _db = db;
        _extractor = extractor;
        _chunker = chunker;
        _embeddingService = embeddingService;
        _vectorAndFtsStore = vectorAndFtsStore;
        _logger = logger;
    }

    public async Task ProcessDocumentAsync(Guid documentId, Guid companyId, CancellationToken cancellationToken)
    {
        var document = await _db.Documents
            .FirstOrDefaultAsync(d => d.Id == documentId && d.CompanyId == companyId, cancellationToken);

        if (document is null)
        {
            _logger.LogWarning("Ingestion skipped: document {DocumentId} not found for company {CompanyId}",
                documentId, companyId);
            return;
        }

        if (document.Status == DocumentStatus.Processed)
        {
            _logger.LogInformation("Document {DocumentId} already processed; skipping embedding regeneration.", documentId);
            return;
        }

        document.Status = DocumentStatus.Processing;
        document.StatusMessage = "Extracting text from PDF...";
        await _db.SaveChangesAsync(cancellationToken);

        try
        {
            _logger.LogInformation(
                "PDF ingestion started: DocumentId={DocumentId}, CompanyId={CompanyId}, FileName={FileName}",
                document.Id, document.CompanyId, document.OriginalFileName);

            var extraction = _extractor.Extract(document.StoragePath);
            document.PageCount = extraction.TotalPages;
            document.WarningsJson = extraction.Warnings.Count > 0
                ? JsonSerializer.Serialize(extraction.Warnings)
                : null;

            _logger.LogInformation(
                "PDF extraction finished: DocumentId={DocumentId}, TotalPages={TotalPages}, ExtractedPages={ExtractedPages}, Warnings={WarningCount}, Outcome={Outcome}",
                document.Id, extraction.TotalPages, extraction.Pages.Count, extraction.Warnings.Count, extraction.OutcomeStatus);

            if (extraction.OutcomeStatus != DocumentStatus.Processed)
            {
                _logger.LogWarning(
                    "PDF ingestion stopped: DocumentId={DocumentId}, Status={Status}, Reason={Reason}",
                    document.Id, extraction.OutcomeStatus, extraction.Message);
                document.Status = extraction.OutcomeStatus;
                document.StatusMessage = extraction.Message;
                document.ProcessedAtUtc = DateTime.UtcNow;
                await _db.SaveChangesAsync(cancellationToken);
                return;
            }

            var chunks = _chunker.ChunkPages(extraction.Pages);
            _logger.LogInformation(
                "PDF chunking finished: DocumentId={DocumentId}, FileName={FileName}, ChunkCount={ChunkCount}, AvgChunkChars={AvgChars}",
                document.Id,
                document.OriginalFileName,
                chunks.Count,
                chunks.Count > 0 ? (int)chunks.Average(c => c.Content.Length) : 0);

            if (chunks.Count == 0)
            {
                document.Status = DocumentStatus.Rejected;
                document.StatusMessage = "No usable text chunks could be created from the PDF.";
                document.ProcessedAtUtc = DateTime.UtcNow;
                await _db.SaveChangesAsync(cancellationToken);
                return;
            }

            document.StatusMessage = $"Generating embeddings for {chunks.Count} chunks...";
            await _db.SaveChangesAsync(cancellationToken);

            var texts = chunks.Select(c => c.Content).ToArray();
            float[][] embeddings = await _embeddingService.GenerateEmbeddingsAsync(texts, cancellationToken);

            var entities = chunks.Select((chunk, idx) => new DocumentChunk
            {
                DocumentId = document.Id,
                CompanyId = document.CompanyId,
                ChunkIndex = chunk.ChunkIndex,
                PageNumberStart = chunk.PageNumberStart,
                PageNumberEnd = chunk.PageNumberEnd,
                Content = chunk.Content,
                Embedding = VectorMath.SerializeEmbedding(embeddings[idx]),
                EmbeddingDimension = embeddings[idx].Length
            }).ToList();

            await _vectorAndFtsStore.DeleteDocumentChunksAsync(document.CompanyId, document.Id, cancellationToken);
            await _vectorAndFtsStore.StoreDocumentChunksAsync(document.CompanyId, document.Id, entities, cancellationToken);

            document.Status = DocumentStatus.Processed;
            document.StatusMessage = extraction.Warnings.Count > 0
                ? $"Processed {entities.Count} chunks with {extraction.Warnings.Count} page warning(s)."
                : $"Processed {entities.Count} chunks successfully.";
            document.ProcessedAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "PDF ingestion complete: DocumentId={DocumentId}, ChunkCount={ChunkCount}, EmbeddingDim={EmbeddingDim}",
                document.Id, entities.Count, embeddings[0].Length);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process document {DocumentId}", documentId);
            document.Status = DocumentStatus.Failed;
            document.StatusMessage = $"Processing failed: {ex.Message}";
            document.ProcessedAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }
    }
}
