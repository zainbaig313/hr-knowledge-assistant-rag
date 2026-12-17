using HRKnowledgeBase.Options;
using Microsoft.Extensions.Options;

namespace HRKnowledgeBase.Storage;

public sealed class LocalPdfStorageService
{
    private readonly string _rootPath;

    public LocalPdfStorageService(IOptions<DocumentUploadOptions> options, IWebHostEnvironment env)
    {
        string configured = options.Value.StorageRootPath;
        _rootPath = Path.IsPathRooted(configured)
            ? Path.GetFullPath(configured)
            : Path.GetFullPath(Path.Combine(env.ContentRootPath, configured));
        Directory.CreateDirectory(_rootPath);
    }

    public async Task<(string StoredFileName, string FullPath)> SaveAsync(
        Guid companyId,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        string companyDir = Path.GetFullPath(Path.Combine(_rootPath, companyId.ToString("N")));
        EnsureUnderRoot(companyDir);
        Directory.CreateDirectory(companyDir);

        string storedFileName = $"{Guid.NewGuid():N}.pdf";
        string fullPath = Path.GetFullPath(Path.Combine(companyDir, storedFileName));
        EnsureUnderRoot(fullPath);

        await using var target = new FileStream(
            fullPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            useAsync: true);
        await file.CopyToAsync(target, cancellationToken);

        return (storedFileName, fullPath);
    }

    public void DeleteIfExists(string storagePath)
    {
        if (string.IsNullOrWhiteSpace(storagePath))
            return;

        string fullPath = Path.GetFullPath(storagePath);
        EnsureUnderRoot(fullPath);

        if (File.Exists(fullPath))
            File.Delete(fullPath);
    }

    private void EnsureUnderRoot(string candidatePath)
    {
        if (!candidatePath.StartsWith(_rootPath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Invalid storage path.");
    }
}
