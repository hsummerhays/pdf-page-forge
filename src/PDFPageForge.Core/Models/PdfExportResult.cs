namespace PDFPageForge.Core.Models;

public sealed class PdfExportResult
{
    public required string OutputPath { get; init; }
    public int ExportedPageCount { get; init; }
    public long OutputFileSizeBytes { get; init; }
}
