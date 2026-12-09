using PDFPageForge.Core.Models;

namespace PDFPageForge.Core.Interfaces;

public interface IDocumentImportService
{
    IReadOnlyCollection<string> SupportedExtensions { get; }

    bool IsSupportedFile(string filePath);

    Task<ImportResult> ImportFilesAsync(
        IEnumerable<string> filePaths,
        CancellationToken cancellationToken = default);
}
