using System.Text.RegularExpressions;
using HRKnowledgeBase.Data;
using HRKnowledgeBase.Models.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace HRKnowledgeBase.Services.Retrieval;

public sealed record VectorCandidate(
    Guid ChunkId,
    Guid DocumentId,
    string DocumentName,
    int PageNumberStart,
    int PageNumberEnd,
    string Content,
    float SimilarityScore);

public sealed record FtsCandidate(
    Guid ChunkId,
    Guid DocumentId,
    string DocumentName,
    int PageNumberStart,
    int PageNumberEnd,
    string Content,
    double Bm25Rank);

public sealed class SqliteVectorAndFtsStore
{
    private readonly ApplicationDbContext _db;
    private readonly string _connectionString;

    public SqliteVectorAndFtsStore(ApplicationDbContext db, IConfiguration configuration)
    {
        _db = db;
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? "Data Source=hrkb.db";
    }

    public async Task StoreDocumentChunksAsync(
        Guid companyId,
        Guid documentId,
        IReadOnlyList<DocumentChunk> chunks,
        CancellationToken cancellationToken)
    {
        if (chunks.Count == 0)
            return;

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

        _db.DocumentChunks.AddRange(chunks);
        await _db.SaveChangesAsync(cancellationToken);

        var connection = (SqliteConnection)_db.Database.GetDbConnection();
        await using var ftsCmd = connection.CreateCommand();
        ftsCmd.CommandText =
            """
            INSERT INTO DocumentChunksFts (ChunkId, CompanyId, Content)
            VALUES ($chunkId, $companyId, $content);
            """;
        var pChunkId = ftsCmd.Parameters.Add("$chunkId", SqliteType.Text);
        var pCompanyId = ftsCmd.Parameters.Add("$companyId", SqliteType.Text);
        var pContent = ftsCmd.Parameters.Add("$content", SqliteType.Text);

        foreach (var chunk in chunks)
        {
            pChunkId.Value = chunk.Id.ToString();
            pCompanyId.Value = companyId.ToString();
            pContent.Value = chunk.Content;
            await ftsCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task DeleteDocumentChunksAsync(
        Guid companyId,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        var chunkIds = await _db.DocumentChunks
            .Where(c => c.CompanyId == companyId && c.DocumentId == documentId)
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);

        if (chunkIds.Count == 0)
            return;

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var deleteFts = connection.CreateCommand();
        deleteFts.CommandText =
            "DELETE FROM DocumentChunksFts WHERE CompanyId = $companyId AND ChunkId = $chunkId;";
        var pCompanyId = deleteFts.Parameters.Add("$companyId", SqliteType.Text);
        pCompanyId.Value = companyId.ToString();
        var pChunkId = deleteFts.Parameters.Add("$chunkId", SqliteType.Text);

        foreach (var id in chunkIds)
        {
            pChunkId.Value = id.ToString();
            await deleteFts.ExecuteNonQueryAsync(cancellationToken);
        }

        await _db.DocumentChunks
            .Where(c => c.CompanyId == companyId && c.DocumentId == documentId)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<VectorCandidate>> SearchVectorAsync(
        Guid companyId,
        float[] queryEmbedding,
        int candidateLimit,
        float minSimilarityThreshold,
        CancellationToken cancellationToken)
    {
        var chunks = await _db.DocumentChunks
            .AsNoTracking()
            .Where(c => c.CompanyId == companyId)
            .Select(c => new
            {
                c.Id,
                c.DocumentId,
                DocumentName = c.Document.OriginalFileName,
                c.PageNumberStart,
                c.PageNumberEnd,
                c.Content,
                c.Embedding
            })
            .ToListAsync(cancellationToken);

        var matches = new List<VectorCandidate>();
        foreach (var c in chunks)
        {
            float[] stored = VectorMath.DeserializeEmbedding(c.Embedding);
            float similarity = VectorMath.CosineSimilarity(queryEmbedding, stored);
            if (similarity < minSimilarityThreshold)
                continue;

            matches.Add(new VectorCandidate(
                c.Id,
                c.DocumentId,
                c.DocumentName,
                c.PageNumberStart,
                c.PageNumberEnd,
                c.Content,
                similarity));
        }

        return matches
            .OrderByDescending(m => m.SimilarityScore)
            .Take(candidateLimit)
            .ToList();
    }

    public async Task<IReadOnlyList<FtsCandidate>> SearchFtsAsync(
        Guid companyId,
        string query,
        int candidateLimit,
        CancellationToken cancellationToken)
    {
        string ftsQuery = BuildSafeFtsQuery(query);
        if (string.IsNullOrWhiteSpace(ftsQuery))
            return [];

        var matchedIds = new List<(Guid ChunkId, double Bm25)>();

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText =
            """
            SELECT ChunkId, bm25(DocumentChunksFts) AS Score
            FROM DocumentChunksFts
            WHERE DocumentChunksFts MATCH $query
              AND CompanyId = $companyId
            ORDER BY Score
            LIMIT $limit;
            """;
        cmd.Parameters.AddWithValue("$query", ftsQuery);
        cmd.Parameters.AddWithValue("$companyId", companyId.ToString());
        cmd.Parameters.AddWithValue("$limit", candidateLimit);

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            if (Guid.TryParse(reader.GetString(0), out var chunkId))
            {
                matchedIds.Add((chunkId, reader.GetDouble(1)));
            }
        }

        if (matchedIds.Count == 0)
            return [];

        var ids = matchedIds.Select(m => m.ChunkId).ToList();
        var chunkMap = await _db.DocumentChunks
            .AsNoTracking()
            .Where(c => c.CompanyId == companyId && ids.Contains(c.Id))
            .Select(c => new
            {
                c.Id,
                c.DocumentId,
                DocumentName = c.Document.OriginalFileName,
                c.PageNumberStart,
                c.PageNumberEnd,
                c.Content
            })
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var results = new List<FtsCandidate>();
        foreach (var (chunkId, bm25) in matchedIds)
        {
            if (chunkMap.TryGetValue(chunkId, out var c))
            {
                results.Add(new FtsCandidate(
                    c.Id,
                    c.DocumentId,
                    c.DocumentName,
                    c.PageNumberStart,
                    c.PageNumberEnd,
                    c.Content,
                    bm25));
            }
        }

        return results;
    }

    private static string BuildSafeFtsQuery(string rawQuery)
    {
        var tokens = Regex.Matches(rawQuery, @"[A-Za-z0-9]+")
            .Select(m => m.Value)
            .Where(t => t.Length >= 2)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(12)
            .ToArray();

        return tokens.Length == 0 ? string.Empty : string.Join(" OR ", tokens.Select(t => $"\"{t}\""));
    }
}
