using System.Text.Json;
using HRKnowledgeBase.Models.DTOs;
using HRKnowledgeBase.Services.Retrieval;

namespace HRKnowledgeBase.Services.Evaluation;

public sealed class EvaluationService
{
    private readonly HybridRetriever _retriever;
    private readonly IWebHostEnvironment _env;
    private EvaluationRunReport? _lastReport;

    public EvaluationService(HybridRetriever retriever, IWebHostEnvironment env)
    {
        _retriever = retriever;
        _env = env;
    }

    public EvaluationRunReport? GetLastReport(Guid companyId) =>
        _lastReport?.CompanyId == companyId ? _lastReport : null;

    public async Task<EvaluationRunReport> RunAsync(
        Guid companyId,
        CancellationToken cancellationToken)
    {
        string datasetPath = Path.Combine(_env.ContentRootPath, "Evaluation", "hr-eval-dataset.json");
        if (!File.Exists(datasetPath))
            throw new FileNotFoundException("Evaluation dataset not found.", datasetPath);

        string json = await File.ReadAllTextAsync(datasetPath, cancellationToken);
        var cases = JsonSerializer.Deserialize<List<EvaluationCase>>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? [];

        var results = new List<EvaluationCaseResult>(cases.Count);

        foreach (var item in cases)
        {
            var retrieved = await _retriever.RetrieveAsync(companyId, item.Question, cancellationToken: cancellationToken);
            var top = retrieved.FirstOrDefault();

            bool noAnswerOk = item.ExpectNoAnswer && retrieved.Count == 0;
            bool retrievalHit = !item.ExpectNoAnswer && retrieved.Any(r =>
                string.Equals(r.DocumentName, item.ExpectedDocumentName, StringComparison.OrdinalIgnoreCase));
            bool citationMatched = !item.ExpectNoAnswer && retrieved.Any(r =>
                string.Equals(r.DocumentName, item.ExpectedDocumentName, StringComparison.OrdinalIgnoreCase) &&
                item.ExpectedPage.HasValue &&
                item.ExpectedPage.Value >= r.PageNumberStart &&
                item.ExpectedPage.Value <= r.PageNumberEnd);

            results.Add(new EvaluationCaseResult(
                item.Id,
                item.Question,
                item.ExpectNoAnswer,
                retrievalHit,
                citationMatched,
                noAnswerOk,
                retrieved.Count,
                top?.DocumentName,
                top?.PageNumberStart));
        }

        int answerableCount = cases.Count(c => !c.ExpectNoAnswer);
        int noAnswerCount = cases.Count(c => c.ExpectNoAnswer);

        var report = new EvaluationRunReport(
            companyId,
            DateTime.UtcNow,
            cases.Count,
            answerableCount == 0 ? 1.0 : (double)results.Count(r => r.RetrievalHit) / answerableCount,
            answerableCount == 0 ? 1.0 : (double)results.Count(r => r.CitationMatched) / answerableCount,
            noAnswerCount == 0 ? 1.0 : (double)results.Count(r => r.NoAnswerHandledCorrectly) / noAnswerCount,
            results);

        _lastReport = report;
        return report;
    }
}
