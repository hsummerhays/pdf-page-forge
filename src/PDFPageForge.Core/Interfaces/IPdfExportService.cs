using PDFPageForge.Core.Models;

namespace PDFPageForge.Core.Interfaces;

public interface IPdfExportService
{
    Task<PdfExportResult> ExportAsync(
        IReadOnlyList<PageItem> pages,
        string outputPath,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default,
        IReadOnlyCollection<string>? protectedSourcePaths = null,
        ImagePageSizeMode imagePageSizeMode = ImagePageSizeMode.Original,
        OutputQualityMode outputQualityMode = OutputQualityMode.Original);
}
