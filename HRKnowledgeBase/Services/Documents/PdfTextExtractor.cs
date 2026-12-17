using HRKnowledgeBase.Models.Enums;
using HRKnowledgeBase.Options;
using Microsoft.Extensions.Options;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using UglyToad.PdfPig.Exceptions;

namespace HRKnowledgeBase.Services.Documents;

public sealed record ExtractedPage(int PageNumber, string Text);

public sealed record PdfExtractionResult(
    DocumentStatus OutcomeStatus,
    string? Message,
    int TotalPages,
    IReadOnlyList<ExtractedPage> Pages,
    IReadOnlyList<string> Warnings);

public sealed class PdfTextExtractor
{
    private readonly DocumentUploadOptions _options;

    public PdfTextExtractor(IOptions<DocumentUploadOptions> options)
    {
        _options = options.Value;
    }

    public PdfExtractionResult Extract(string filePath)
    {
        var warnings = new List<string>();
        var extractedPages = new List<ExtractedPage>();

        try
        {
            using var pdf = PdfDocument.Open(filePath);
            int totalPages = pdf.NumberOfPages;

            if (totalPages == 0)
            {
                return new PdfExtractionResult(
                    DocumentStatus.Rejected,
                    "PDF contains zero pages.",
                    0,
                    extractedPages,
                    warnings);
            }

            if (totalPages > _options.MaxPageCount)
            {
                return new PdfExtractionResult(
                    DocumentStatus.Rejected,
                    $"PDF exceeds maximum allowed page count of {_options.MaxPageCount} (found {totalPages}).",
                    totalPages,
                    extractedPages,
                    warnings);
            }

            int totalCharacters = 0;
            foreach (var page in pdf.GetPages())
            {
                string pageText = ContentOrderTextExtractor.GetText(page)?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(pageText))
                {
                    warnings.Add($"Page {page.Number} contains no extractable text (empty or scanned; OCR is not supported).");
                    continue;
                }

                totalCharacters += pageText.Length;
                extractedPages.Add(new ExtractedPage(page.Number, pageText));
            }

            if (extractedPages.Count == 0)
            {
                return new PdfExtractionResult(
                    DocumentStatus.Rejected,
                    "PDF contains no extractable text (likely a scanned PDF). OCR is not supported.",
                    totalPages,
                    extractedPages,
                    warnings);
            }

            if (totalCharacters < _options.MinExtractableCharacters)
            {
                return new PdfExtractionResult(
                    DocumentStatus.Rejected,
                    $"PDF contains insufficient usable text ({totalCharacters} characters; minimum {_options.MinExtractableCharacters}).",
                    totalPages,
                    extractedPages,
                    warnings);
            }

            return new PdfExtractionResult(
                DocumentStatus.Processed,
                warnings.Count > 0
                    ? $"Processed with {warnings.Count} page warning(s)."
                    : "Processed successfully.",
                totalPages,
                extractedPages,
                warnings);
        }
        catch (PdfDocumentEncryptedException)
        {
            return new PdfExtractionResult(
                DocumentStatus.Rejected,
                "Password-protected PDFs are not supported.",
                0,
                extractedPages,
                warnings);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new PdfExtractionResult(
                DocumentStatus.Failed,
                $"PDF could not be read or is corrupted: {ex.Message}",
                0,
                extractedPages,
                warnings);
        }
    }
}
