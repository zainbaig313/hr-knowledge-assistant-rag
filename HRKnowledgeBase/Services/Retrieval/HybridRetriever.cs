using HRKnowledgeBase.Options;
using HRKnowledgeBase.Services.Embeddings;
using Microsoft.Extensions.Options;

namespace HRKnowledgeBase.Services.Retrieval;

public sealed record RetrievedChunk(
    Guid ChunkId,
    Guid DocumentId,
    string DocumentName,
    int PageNumberStart,
    int PageNumberEnd,
    string Content,
    float? VectorSimilarity,
    double RrfScore,
    int Rank);

public sealed class HybridRetriever
{
    private readonly EmbeddingService _embeddingService;
    private readonly SqliteVectorAndFtsStore _store;
    private readonly RagOptions _options;
    private readonly ILogger<HybridRetriever> _logger;

    public HybridRetriever(
        EmbeddingService embeddingService,
        SqliteVectorAndFtsStore store,
        IOptions<RagOptions> options,
        ILogger<HybridRetriever> logger)
    {
        _embeddingService = embeddingService;
        _store = store;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<IReadOnlyList<RetrievedChunk>> RetrieveAsync(
        Guid companyId,
        string query,
        int? topKOverride = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
            throw new ArgumentException("Query cannot be empty.", nameof(query));

        int topK = topKOverride ?? _options.TopK;
        int candidateLimit = Math.Max(topK * 3, 15);

        _logger.LogInformation(
            "Retrieval started: CompanyId={CompanyId}, Query=\"{Query}\", TopK={TopK}, MinSimilarity={MinSimilarity}",
            companyId, query, topK, _options.MinSimilarityThreshold);

        float[] queryEmbedding = await _embeddingService.GenerateQueryEmbeddingAsync(query, cancellationToken);
        _logger.LogInformation(
            "Query embedding generated: CompanyId={CompanyId}, Dimension={Dimension}, Preview=[{Preview}]",
            companyId,
            queryEmbedding.Length,
            string.Join(", ", queryEmbedding.Take(5).Select(v => v.ToString("F4"))));

        var vectorResults = await _store.SearchVectorAsync(
            companyId,
            queryEmbedding,
            candidateLimit,
            _options.MinSimilarityThreshold,
            cancellationToken);

        var ftsResults = await _store.SearchFtsAsync(
            companyId,
            query,
            candidateLimit,
            cancellationToken);

        _logger.LogInformation(
            "Retrieval candidates: CompanyId={CompanyId}, VectorMatches={VectorCount}, FtsMatches={FtsCount}",
            companyId, vectorResults.Count, ftsResults.Count);

        foreach (var v in vectorResults.Take(5))
        {
            _logger.LogInformation(
                "  [Vector] ChunkId={ChunkId}, File={File}, Pages={PStart}-{PEnd}, Cosine={Score:F4}",
                v.ChunkId, v.DocumentName, v.PageNumberStart, v.PageNumberEnd, v.SimilarityScore);
        }

        foreach (var f in ftsResults.Take(5))
        {
            _logger.LogInformation(
                "  [FTS5]   ChunkId={ChunkId}, File={File}, Pages={PStart}-{PEnd}, BM25={Score:F4}",
                f.ChunkId, f.DocumentName, f.PageNumberStart, f.PageNumberEnd, f.Bm25Rank);
        }

        // Require at least one semantic match above threshold or an FTS match
        if (vectorResults.Count == 0 && ftsResults.Count == 0)
        {
            _logger.LogInformation("No relevant chunks found for company {CompanyId}", companyId);
            return [];
        }

        var fused = FuseWithRrf(vectorResults, ftsResults, _options.RrfK, topK);
        _logger.LogInformation(
            "Hybrid retrieval RRF fused result: CompanyId={CompanyId}, FinalCount={FusedCount}",
            companyId, fused.Count);

        foreach (var r in fused)
        {
            string preview = r.Content.Length <= 180 ? r.Content : r.Content[..180] + "...";
            _logger.LogInformation(
                "  [RRF #{Rank}] ChunkId={ChunkId}, File={File}, Pages={PStart}-{PEnd}, RrfScore={Rrf:F5}, Cosine={Sim}, Preview=\"{Preview}\"",
                r.Rank, r.ChunkId, r.DocumentName, r.PageNumberStart, r.PageNumberEnd, r.RrfScore,
                r.VectorSimilarity?.ToString("F4") ?? "n/a", preview.Replace('\n', ' '));
        }

        return fused;
    }

    public static IReadOnlyList<RetrievedChunk> FuseWithRrf(
        IReadOnlyList<VectorCandidate> vectorResults,
        IReadOnlyList<FtsCandidate> ftsResults,
        int rrfK,
        int topK)
    {
        var scores = new Dictionary<Guid, (
            Guid DocumentId,
            string DocumentName,
            int PageStart,
            int PageEnd,
            string Content,
            float? Similarity,
            double RrfScore)>();

        for (int i = 0; i < vectorResults.Count; i++)
        {
            var v = vectorResults[i];
            double contribution = 1.0 / (rrfK + i + 1);
            scores[v.ChunkId] = (
                v.DocumentId,
                v.DocumentName,
                v.PageNumberStart,
                v.PageNumberEnd,
                v.Content,
                v.SimilarityScore,
                contribution);
        }

        for (int i = 0; i < ftsResults.Count; i++)
        {
            var f = ftsResults[i];
            double contribution = 1.0 / (rrfK + i + 1);
            if (scores.TryGetValue(f.ChunkId, out var existing))
            {
                scores[f.ChunkId] = existing with { RrfScore = existing.RrfScore + contribution };
            }
            else
            {
                scores[f.ChunkId] = (
                    f.DocumentId,
                    f.DocumentName,
                    f.PageNumberStart,
                    f.PageNumberEnd,
                    f.Content,
                    null,
                    contribution);
            }
        }

        return scores
            .OrderByDescending(kv => kv.Value.RrfScore)
            .Take(topK)
            .Select((kv, index) => new RetrievedChunk(
                kv.Key,
                kv.Value.DocumentId,
                kv.Value.DocumentName,
                kv.Value.PageStart,
                kv.Value.PageEnd,
                kv.Value.Content,
                kv.Value.Similarity,
                kv.Value.RrfScore,
                index + 1))
            .ToList();
    }
}
