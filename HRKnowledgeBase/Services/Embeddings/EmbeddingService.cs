using System.Net.Http.Json;
using System.Text.Json.Serialization;
using HRKnowledgeBase.Options;
using Microsoft.Extensions.Options;

namespace HRKnowledgeBase.Services.Embeddings;

public sealed class EmbeddingService
{
    private readonly HttpClient _httpClient;
    private readonly OllamaOptions _options;
    private readonly ILogger<EmbeddingService> _logger;

    public EmbeddingService(
        HttpClient httpClient,
        IOptions<OllamaOptions> options,
        ILogger<EmbeddingService> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;

        _httpClient.BaseAddress ??= new Uri(_options.BaseUrl.TrimEnd('/') + "/");
        _httpClient.Timeout = TimeSpan.FromSeconds(_options.TimeoutSeconds);
    }

    public async Task<float[]> GenerateQueryEmbeddingAsync(
        string query,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query))
            throw new ArgumentException("Query cannot be empty.", nameof(query));

        var embeddings = await GenerateEmbeddingsAsync([query], cancellationToken);
        return embeddings[0];
    }

    public async Task<float[][]> GenerateEmbeddingsAsync(
        IReadOnlyList<string> texts,
        CancellationToken cancellationToken)
    {
        if (texts is null || texts.Count == 0)
            return [];

        if (texts.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Texts cannot contain empty or whitespace-only values.", nameof(texts));

        int batchSize = Math.Max(1, _options.BatchSize);
        var allEmbeddings = new List<float[]>(texts.Count);
        int? expectedDimension = null;

        for (int offset = 0; offset < texts.Count; offset += batchSize)
        {
            var batch = texts.Skip(offset).Take(batchSize).ToArray();
            var request = new
            {
                model = _options.EmbeddingModel,
                input = batch
            };

            HttpResponseMessage response;
            try
            {
                response = await _httpClient.PostAsJsonAsync("api/embed", request, cancellationToken);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                _logger.LogError(ex, "Ollama embedding request failed for model {Model}", _options.EmbeddingModel);
                throw new HttpRequestException($"Ollama embedding service is unavailable: {ex.Message}", ex);
            }

            if (!response.IsSuccessStatusCode)
            {
                string errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
                throw new HttpRequestException(
                    $"Ollama returned {(int)response.StatusCode}: {errorBody}");
            }

            var result = await response.Content.ReadFromJsonAsync<OllamaEmbedResponse>(cancellationToken);
            if (result?.Embeddings is null || result.Embeddings.Length != batch.Length)
            {
                throw new InvalidOperationException(
                    $"Ollama returned {result?.Embeddings?.Length ?? 0} embeddings for {batch.Length} inputs.");
            }

            foreach (var vector in result.Embeddings)
            {
                if (vector.Length == 0 || vector.Any(v => !float.IsFinite(v)))
                    throw new InvalidOperationException("Ollama returned an empty or non-finite embedding vector.");

                expectedDimension ??= vector.Length;
                if (vector.Length != expectedDimension.Value)
                    throw new InvalidOperationException(
                        $"Inconsistent embedding dimensions: expected {expectedDimension.Value}, got {vector.Length}.");

                allEmbeddings.Add(vector);
            }
        }

        _logger.LogInformation("Generated {Count} embeddings (dim={Dim}) using {Model}",
            allEmbeddings.Count, expectedDimension, _options.EmbeddingModel);

        return allEmbeddings.ToArray();
    }

    private sealed class OllamaEmbedResponse
    {
        [JsonPropertyName("embeddings")]
        public float[][] Embeddings { get; set; } = [];
    }
}
