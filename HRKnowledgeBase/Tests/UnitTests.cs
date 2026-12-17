using System.Text;
using HRKnowledgeBase.Options;
using HRKnowledgeBase.Services.Documents;
using HRKnowledgeBase.Services.Retrieval;
using HRKnowledgeBase.Validators;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace HRKnowledgeBase.Tests;

public sealed class UnitTests
{
    [Fact]
    public void TextChunker_PreservesPageNumbersAndSkipsEmptyPages()
    {
        var chunker = new TextChunker(Microsoft.Extensions.Options.Options.Create(new RagOptions
        {
            ChunkSize = 50,
            ChunkOverlap = 10
        }));

        var pages = new List<ExtractedPage>
        {
            new(1, "Employees receive 20 days of annual paid leave per calendar year."),
            new(2, "   "),
            new(3, "Remote work reimbursement is capped at $500 annually.")
        };

        var chunks = chunker.ChunkPages(pages);

        Assert.NotEmpty(chunks);
        Assert.Contains(chunks, c => c.PageNumberStart == 1 && c.PageNumberEnd == 1);
        Assert.DoesNotContain(chunks, c => c.PageNumberStart == 2);
        Assert.Contains(chunks, c => c.PageNumberStart == 3 && c.PageNumberEnd == 3);
    }

    [Fact]
    public void VectorMath_RoundTripsAndComputesCosineSimilarity()
    {
        float[] v1 = [1f, 0f, 0f];
        float[] v2 = [1f, 0f, 0f];
        float[] v3 = [0f, 1f, 0f];

        byte[] serialized = VectorMath.SerializeEmbedding(v1);
        float[] deserialized = VectorMath.DeserializeEmbedding(serialized);

        Assert.Equal(v1, deserialized);
        Assert.Equal(1f, VectorMath.CosineSimilarity(v1, v2), 4);
        Assert.Equal(0f, VectorMath.CosineSimilarity(v1, v3), 4);
    }

    [Fact]
    public void HybridRetriever_FuseWithRrf_DeduplicatesAndRanksCombinedHitsHigher()
    {
        var sharedId = Guid.NewGuid();
        var vecOnlyId = Guid.NewGuid();
        var ftsOnlyId = Guid.NewGuid();
        var docId = Guid.NewGuid();

        var vecResults = new List<VectorCandidate>
        {
            new(vecOnlyId, docId, "handbook.pdf", 1, 1, "vec only", 0.85f),
            new(sharedId, docId, "handbook.pdf", 2, 2, "shared chunk", 0.80f)
        };

        var ftsResults = new List<FtsCandidate>
        {
            new(sharedId, docId, "handbook.pdf", 2, 2, "shared chunk", -2.5),
            new(ftsOnlyId, docId, "handbook.pdf", 3, 3, "fts only", -1.2)
        };

        var fused = HybridRetriever.FuseWithRrf(vecResults, ftsResults, rrfK: 60, topK: 5);

        Assert.Equal(3, fused.Count);
        Assert.Equal(sharedId, fused[0].ChunkId);
        Assert.Equal(1, fused[0].Rank);
    }

    [Fact]
    public async Task PdfFileValidator_RejectsInvalidExtensionAndBadSignature()
    {
        var validator = new PdfFileValidator(Microsoft.Extensions.Options.Options.Create(new DocumentUploadOptions()));

        var txtStream = new MemoryStream(Encoding.UTF8.GetBytes("not a pdf"));
        var txtFile = new FormFile(txtStream, 0, txtStream.Length, "file", "notes.txt")
        {
            Headers = new HeaderDictionary(),
            ContentType = "text/plain"
        };

        await Assert.ThrowsAsync<ArgumentException>(() =>
            validator.ValidateAndComputeHashAsync(txtFile, CancellationToken.None));

        var fakePdfStream = new MemoryStream(Encoding.UTF8.GetBytes("NOT_PDF_HEADER"));
        var fakePdf = new FormFile(fakePdfStream, 0, fakePdfStream.Length, "file", "fake.pdf")
        {
            Headers = new HeaderDictionary(),
            ContentType = "application/pdf"
        };

        await Assert.ThrowsAsync<ArgumentException>(() =>
            validator.ValidateAndComputeHashAsync(fakePdf, CancellationToken.None));
    }
}
