using System.IO;
using System.Windows.Media.Imaging;
using PDFPageForge.Core.Interfaces;
using PDFPageForge.Core.Models;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace PDFPageForge.Core.Services;

public sealed class DocumentImportService : IDocumentImportService
{
    private static readonly HashSet<string> PdfExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf"
    };

    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".bmp", ".tif", ".tiff"
    };

    private static readonly string[] AllSupportedExtensions =
    [
        ".pdf", ".png", ".jpg", ".jpeg", ".bmp", ".tif", ".tiff"
    ];

    public IReadOnlyCollection<string> SupportedExtensions => AllSupportedExtensions;

    public bool IsSupportedFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return false;
        }

        string ext = Path.GetExtension(filePath);
        return PdfExtensions.Contains(ext) || ImageExtensions.Contains(ext);
    }

    public Task<ImportResult> ImportFilesAsync(
        IEnumerable<string> filePaths,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filePaths);

        return Task.Run(() =>
        {
            var documents = new List<SourceDocument>();
            var pages = new List<PageItem>();
            var errors = new List<ImportError>();

            foreach (string rawPath in filePaths)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (string.IsNullOrWhiteSpace(rawPath))
                {
                    continue;
                }

                string fullPath;
                try
                {
                    fullPath = Path.GetFullPath(rawPath);
                }
                catch (Exception ex)
                {
                    errors.Add(new ImportError(rawPath, rawPath, $"Invalid file path: {ex.Message}"));
                    continue;
                }

                string fileName = Path.GetFileName(fullPath);

                if (!File.Exists(fullPath))
                {
                    errors.Add(new ImportError(fullPath, fileName, "File does not exist."));
                    continue;
                }

                string ext = Path.GetExtension(fullPath);
                if (!IsSupportedFile(fullPath))
                {
                    errors.Add(new ImportError(fullPath, fileName, $"Unsupported file format '{ext}'."));
                    continue;
                }

                try
                {
                    var fileInfo = new FileInfo(fullPath);
                    if (fileInfo.Length == 0)
                    {
                        errors.Add(new ImportError(fullPath, fileName, "File is empty (0 bytes)."));
                        continue;
                    }

                    if (PdfExtensions.Contains(ext))
                    {
                        ImportPdf(fullPath, fileName, fileInfo.Length, documents, pages, cancellationToken);
                    }
                    else
                    {
                        ImportImage(fullPath, fileName, fileInfo.Length, documents, pages, cancellationToken);
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (UnauthorizedAccessException)
                {
                    errors.Add(new ImportError(fullPath, fileName, "Access denied. Check file permissions."));
                }
                catch (IOException ex)
                {
                    errors.Add(new ImportError(fullPath, fileName, $"Unable to read file: {ex.Message}"));
                }
                catch (PdfReaderException ex)
                {
                    string message = IsPasswordRelated(ex.Message)
                        ? "This PDF is password-protected or encrypted and cannot be imported."
                        : $"Invalid or corrupted PDF file: {ex.Message}";
                    errors.Add(new ImportError(fullPath, fileName, message));
                }
                catch (Exception ex) when (ex is FileFormatException or NotSupportedException)
                {
                    errors.Add(new ImportError(fullPath, fileName, $"Corrupted or unsupported image file: {ex.Message}"));
                }
                catch (Exception ex)
                {
                    errors.Add(new ImportError(fullPath, fileName, $"Failed to import file: {ex.Message}"));
                }
            }

            return new ImportResult
            {
                Documents = documents,
                Pages = pages,
                Errors = errors
            };
        }, cancellationToken);
    }

    private static void ImportPdf(
        string fullPath,
        string fileName,
        long fileSizeBytes,
        List<SourceDocument> documents,
        List<PageItem> pages,
        CancellationToken cancellationToken)
    {
        using var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var pdfDocument = PdfReader.Open(stream, PdfDocumentOpenMode.Import);

        if (pdfDocument.PageCount == 0)
        {
            throw new PdfReaderException("The PDF document contains no pages.");
        }

        var sourceDoc = new SourceDocument
        {
            FilePath = fullPath,
            FileName = fileName,
            DocumentType = SourceDocumentType.Pdf,
            PageCount = pdfDocument.PageCount,
            FileSizeBytes = fileSizeBytes
        };

        documents.Add(sourceDoc);

        for (int i = 0; i < pdfDocument.PageCount; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            PdfPage pdfPage = pdfDocument.Pages[i];
            double widthPoints = pdfPage.Width.Point;
            double heightPoints = pdfPage.Height.Point;

            int intrinsicRotate = PageItem.NormalizeRotation(pdfPage.Rotate);
            if (intrinsicRotate is 90 or 270)
            {
                (widthPoints, heightPoints) = (heightPoints, widthPoints);
            }

            pages.Add(new PageItem
            {
                SourceDocumentId = sourceDoc.Id,
                SourceFilePath = fullPath,
                SourceFileName = fileName,
                SourceType = SourceDocumentType.Pdf,
                SourcePageNumber = i + 1,
                WidthPoints = widthPoints,
                HeightPoints = heightPoints,
                RotationDegrees = 0
            });
        }
    }

    private static void ImportImage(
        string fullPath,
        string fileName,
        long fileSizeBytes,
        List<SourceDocument> documents,
        List<PageItem> pages,
        CancellationToken cancellationToken)
    {
        using var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var decoder = BitmapDecoder.Create(
            stream,
            BitmapCreateOptions.DelayCreation,
            BitmapCacheOption.None);

        if (decoder.Frames.Count == 0)
        {
            throw new FileFormatException("Image file contains no frames.");
        }

        var sourceDoc = new SourceDocument
        {
            FilePath = fullPath,
            FileName = fileName,
            DocumentType = SourceDocumentType.Image,
            PageCount = decoder.Frames.Count,
            FileSizeBytes = fileSizeBytes
        };

        documents.Add(sourceDoc);

        for (int i = 0; i < decoder.Frames.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            BitmapFrame frame = decoder.Frames[i];
            int pixelWidth = frame.PixelWidth;
            int pixelHeight = frame.PixelHeight;

            if (pixelWidth <= 0 || pixelHeight <= 0)
            {
                throw new FileFormatException($"Image frame {i + 1} has invalid dimensions.");
            }

            double dpiX = frame.DpiX >= 1.0 ? frame.DpiX : 96.0;
            double dpiY = frame.DpiY >= 1.0 ? frame.DpiY : 96.0;

            double widthPoints = pixelWidth * 72.0 / dpiX;
            double heightPoints = pixelHeight * 72.0 / dpiY;

            pages.Add(new PageItem
            {
                SourceDocumentId = sourceDoc.Id,
                SourceFilePath = fullPath,
                SourceFileName = fileName,
                SourceType = SourceDocumentType.Image,
                SourcePageNumber = i + 1,
                WidthPoints = widthPoints,
                HeightPoints = heightPoints,
                DpiX = dpiX,
                DpiY = dpiY,
                PixelWidth = pixelWidth,
                PixelHeight = pixelHeight,
                RotationDegrees = 0
            });
        }
    }

    private static bool IsPasswordRelated(string message)
    {
        return message.Contains("password", StringComparison.OrdinalIgnoreCase)
            || message.Contains("encrypt", StringComparison.OrdinalIgnoreCase)
            || message.Contains("security", StringComparison.OrdinalIgnoreCase);
    }
}
