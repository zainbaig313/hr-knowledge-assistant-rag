using HRKnowledgeBase.Options;
using Microsoft.Extensions.Options;

namespace HRKnowledgeBase.Services.Documents;

public sealed record TextChunkItem(
    int ChunkIndex,
    int PageNumberStart,
    int PageNumberEnd,
    string Content);

public sealed class TextChunker
{
    private static readonly string[] Separators = ["\n\n", "\n", ". ", " ", ""];
    private readonly RagOptions _options;

    public TextChunker(IOptions<RagOptions> options)
    {
        _options = options.Value;
    }

    public IReadOnlyList<TextChunkItem> ChunkPages(IReadOnlyList<ExtractedPage> pages)
    {
        int chunkSize = _options.ChunkSize;
        int chunkOverlap = _options.ChunkOverlap;

        if (chunkSize <= 0)
            throw new ArgumentException("ChunkSize must be greater than zero.");
        if (chunkOverlap < 0 || chunkOverlap >= chunkSize)
            throw new ArgumentException("ChunkOverlap must be >= 0 and < ChunkSize.");

        var result = new List<TextChunkItem>();
        int chunkIndex = 0;

        foreach (var page in pages)
        {
            string content = page.Text;
            if (string.IsNullOrWhiteSpace(content))
                continue;

            int start = 0;
            while (start < content.Length)
            {
                int end = Math.Min(start + chunkSize, content.Length);

                if (end < content.Length)
                {
                    foreach (string separator in Separators)
                    {
                        if (separator.Length == 0)
                            continue;

                        int pos = content.LastIndexOf(
                            separator,
                            end - 1,
                            end - start,
                            StringComparison.Ordinal);

                        if (pos >= start)
                        {
                            end = pos + separator.Length;
                            break;
                        }
                    }
                }

                string chunkText = content[start..end].Trim();
                if (!string.IsNullOrWhiteSpace(chunkText))
                {
                    result.Add(new TextChunkItem(
                        chunkIndex++,
                        page.PageNumber,
                        page.PageNumber,
                        chunkText));
                }

                if (end >= content.Length)
                    break;

                start = Math.Max(start + 1, end - chunkOverlap);
            }
        }

        return result;
    }
}
