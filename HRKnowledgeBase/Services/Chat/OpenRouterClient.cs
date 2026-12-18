using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using HRKnowledgeBase.Options;
using Microsoft.Extensions.Options;

namespace HRKnowledgeBase.Services.Chat;

public sealed record ChatCompletionMessage(string Role, string Content);

public sealed class OpenRouterClient
{
    private readonly HttpClient _httpClient;
    private readonly OpenRouterOptions _options;
    private readonly ILogger<OpenRouterClient> _logger;

    public OpenRouterClient(
        HttpClient httpClient,
        IOptions<OpenRouterOptions> options,
        ILogger<OpenRouterClient> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;

        _httpClient.BaseAddress ??= new Uri(_options.BaseUrl.TrimEnd('/') + "/");
        _httpClient.Timeout = TimeSpan.FromSeconds(_options.TimeoutSeconds);
    }

    public async Task<string> CompleteChatAsync(
        IReadOnlyList<ChatCompletionMessage> messages,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            throw new InvalidOperationException(
                "OpenRouter:ApiKey is not configured. Set OpenRouter__ApiKey in environment variables or user secrets.");
        }

        var payload = new Dictionary<string, object?>
        {
            ["model"] = _options.Model,
            ["messages"] = messages.Select(m => new { role = m.Role, content = m.Content }).ToArray(),
            ["temperature"] = _options.Temperature,
            ["max_tokens"] = _options.MaxTokens
        };

        if (_options.EnableReasoning)
        {
            payload["reasoning"] = new { enabled = true };
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);

        _logger.LogInformation(
            "Sending chat completion request to OpenRouter: Model={Model}, Temperature={Temp}, MaxTokens={MaxTokens}, MessageCount={Count}",
            _options.Model, _options.Temperature, _options.MaxTokens, messages.Count);
        foreach (var msg in messages)
        {
            _logger.LogInformation("  [LLM Prompt:{Role}] {Content}", msg.Role, msg.Content);
        }

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(request, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogError(ex, "OpenRouter request failed for model {Model}", _options.Model);
            throw new HttpRequestException($"OpenRouter service is unavailable: {ex.Message}", ex);
        }

        if (!response.IsSuccessStatusCode)
        {
            string errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogWarning("OpenRouter returned {StatusCode}: {Error}", (int)response.StatusCode, errorBody);
            throw new HttpRequestException(
                $"OpenRouter returned status {(int)response.StatusCode}.");
        }

        var result = await response.Content.ReadFromJsonAsync<OpenRouterResponse>(cancellationToken);
        string? content = result?.Choices?.FirstOrDefault()?.Message?.Content?.Trim();
        if (string.IsNullOrWhiteSpace(content))
            throw new InvalidOperationException("OpenRouter returned an empty response.");

        _logger.LogInformation("OpenRouter response received (Model={Model}): {Content}", _options.Model, content);

        return content;
    }

    private sealed class OpenRouterResponse
    {
        [JsonPropertyName("choices")]
        public List<Choice>? Choices { get; set; }
    }

    private sealed class Choice
    {
        [JsonPropertyName("message")]
        public ChoiceMessage? Message { get; set; }
    }

    private sealed class ChoiceMessage
    {
        [JsonPropertyName("content")]
        public string? Content { get; set; }
    }
}
