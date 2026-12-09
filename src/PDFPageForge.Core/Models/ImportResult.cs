namespace PDFPageForge.Core.Models;

public sealed record ImportError(string FilePath, string FileName, string Message);

public sealed class ImportResult
{
    public IReadOnlyList<SourceDocument> Documents { get; init; } = [];
    public IReadOnlyList<PageItem> Pages { get; init; } = [];
    public IReadOnlyList<ImportError> Errors { get; init; } = [];

    public bool HasErrors => Errors.Count > 0;
}
