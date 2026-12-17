namespace HRKnowledgeBase.Models.DTOs;

public sealed record EvaluationCase(
    string Id,
    string Question,
    string? ExpectedDocumentName,
    int? ExpectedPage,
    IReadOnlyList<string> ExpectedKeywords,
    bool ExpectNoAnswer);

public sealed record EvaluationCaseResult(
    string Id,
    string Question,
    bool ExpectNoAnswer,
    bool RetrievalHit,
    bool CitationMatched,
    bool NoAnswerHandledCorrectly,
    int RetrievedCount,
    string? TopDocumentName,
    int? TopPageNumber);

public sealed record EvaluationRunReport(
    Guid CompanyId,
    DateTime ExecutedAtUtc,
    int TotalCases,
    double RetrievalHitRate,
    double CitationMatchRate,
    double NoAnswerAccuracy,
    IReadOnlyList<EvaluationCaseResult> Results);
