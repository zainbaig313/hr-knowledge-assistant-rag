using System.Security.Cryptography;
using HRKnowledgeBase.Options;
using Microsoft.Extensions.Options;

namespace HRKnowledgeBase.Validators;

public sealed class PdfFileValidator
{
    private static readonly byte[] PdfMagicBytes = "%PDF-"u8.ToArray();
    private readonly DocumentUploadOptions _options;

    public PdfFileValidator(IOptions<DocumentUploadOptions> options)
    {
        _options = options.Value;
    }

    public async Task<string> ValidateAndComputeHashAsync(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            throw new ArgumentException("Uploaded file is empty.");

        if (file.Length > _options.MaxFileSizeBytes)
            throw new ArgumentException(
                $"File size exceeds the maximum allowed limit of {_options.MaxFileSizeBytes / (1024 * 1024)} MB.");

        string extension = Path.GetExtension(file.FileName);
        if (!string.Equals(extension, ".pdf", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Only .pdf files are supported.");

        if (!string.Equals(file.ContentType, "application/pdf", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(file.ContentType, "application/x-pdf", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Invalid MIME type. Only application/pdf is allowed.");
        }

        await using var stream = file.OpenReadStream();
        byte[] header = new byte[PdfMagicBytes.Length];
        int bytesRead = await stream.ReadAsync(header.AsMemory(0, header.Length), cancellationToken);
        if (bytesRead < PdfMagicBytes.Length || !header.AsSpan().SequenceEqual(PdfMagicBytes))
            throw new ArgumentException("Invalid PDF file signature.");

        stream.Position = 0;
        byte[] hashBytes = await SHA256.HashDataAsync(stream, cancellationToken);
        return Convert.ToHexString(hashBytes);
    }
}
