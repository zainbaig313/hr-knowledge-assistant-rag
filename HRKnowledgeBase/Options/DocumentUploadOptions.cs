namespace HRKnowledgeBase.Options;

public sealed class DocumentUploadOptions
{
    public const string SectionName = "DocumentUpload";

    public string StorageRootPath { get; set; } = "Storage/Uploads";
    public long MaxFileSizeBytes { get; set; } = 10 * 1024 * 1024; // 10 MB
    public int MaxPageCount { get; set; } = 200;
    public int MinExtractableCharacters { get; set; } = 50;
}
