namespace PDFPageForge.Core.Models;

public sealed class SourceDocument
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string FilePath { get; init; }
    public required string FileName { get; init; }
    public SourceDocumentType DocumentType { get; init; }
    public int PageCount { get; init; }
    public long FileSizeBytes { get; init; }
}
