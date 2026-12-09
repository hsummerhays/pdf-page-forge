using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PDFPageForge.Core.Interfaces;
using PDFPageForge.Core.Models;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace PDFPageForge.Core.Services;

public sealed class PdfExportService : IPdfExportService
{
    public Task<PdfExportResult> ExportAsync(
        IReadOnlyList<PageItem> pages,
        string outputPath,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default,
        IReadOnlyCollection<string>? protectedSourcePaths = null,
        ImagePageSizeMode imagePageSizeMode = ImagePageSizeMode.Original,
        OutputQualityMode outputQualityMode = OutputQualityMode.Original)
    {
        ArgumentNullException.ThrowIfNull(pages);
        if (pages.Count == 0)
        {
            throw new ArgumentException("At least one page must be selected for export.", nameof(pages));
        }

        if (string.IsNullOrWhiteSpace(outputPath))
        {
            throw new ArgumentException("Output path cannot be empty.", nameof(outputPath));
        }

        string fullOutputPath = Path.GetFullPath(outputPath);

        // Protect all loaded source files from accidental overwrite,
        // including workspace files whose pages are all unchecked.
        foreach (PageItem page in pages)
        {
            EnsureNotSourceFile(page.SourceFilePath, fullOutputPath, page.SourceFileName);
        }

        if (protectedSourcePaths is not null)
        {
            foreach (string sourcePath in protectedSourcePaths)
            {
                if (!string.IsNullOrWhiteSpace(sourcePath))
                {
                    EnsureNotSourceFile(sourcePath, fullOutputPath, Path.GetFileName(sourcePath));
                }
            }
        }

        return Task.Run(() =>
        {
            string? outputDirectory = Path.GetDirectoryName(fullOutputPath);
            if (string.IsNullOrWhiteSpace(outputDirectory))
            {
                throw new InvalidOperationException("Invalid output directory.");
            }

            Directory.CreateDirectory(outputDirectory);

            string tempPath = Path.Combine(
                outputDirectory,
                $".{Path.GetFileName(fullOutputPath)}.{Guid.NewGuid():N}.tmp");

            var openedPdfs = new Dictionary<string, PdfDocument>(StringComparer.OrdinalIgnoreCase);
            var disposables = new List<IDisposable>();

            try
            {
                using var outputDoc = new PdfDocument();
                outputDoc.Info.Title = Path.GetFileNameWithoutExtension(fullOutputPath);
                outputDoc.Info.Creator = "PDFPageForge";

                if (outputQualityMode != OutputQualityMode.Original)
                {
                    outputDoc.Options.CompressContentStreams = true;
                    outputDoc.Options.FlateEncodeMode = PdfFlateEncodeMode.BestCompression;
                }

                int total = pages.Count;
                for (int i = 0; i < total; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    PageItem item = pages[i];
                    if (item.SourceType == SourceDocumentType.Pdf)
                    {
                        AppendPdfPage(outputDoc, item, openedPdfs, disposables);
                    }
                    else
                    {
                        AppendImagePage(outputDoc, item, disposables, imagePageSizeMode, outputQualityMode);
                    }

                    progress?.Report((double)(i + 1) / total);
                }

                cancellationToken.ThrowIfCancellationRequested();
                outputDoc.Save(tempPath);

                File.Move(tempPath, fullOutputPath, overwrite: true);

                var outputInfo = new FileInfo(fullOutputPath);
                return new PdfExportResult
                {
                    OutputPath = fullOutputPath,
                    ExportedPageCount = total,
                    OutputFileSizeBytes = outputInfo.Length
                };
            }
            catch
            {
                TryDeleteFile(tempPath);
                throw;
            }
            finally
            {
                foreach (PdfDocument doc in openedPdfs.Values)
                {
                    doc.Dispose();
                }

                foreach (IDisposable disposable in disposables)
                {
                    disposable.Dispose();
                }
            }
        }, cancellationToken);
    }

    private static void AppendPdfPage(
        PdfDocument outputDoc,
        PageItem item,
        Dictionary<string, PdfDocument> openedPdfs,
        List<IDisposable> disposables)
    {
        if (!openedPdfs.TryGetValue(item.SourceFilePath, out PdfDocument? sourceDoc))
        {
            var stream = new FileStream(
                item.SourceFilePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            disposables.Add(stream);

            sourceDoc = PdfReader.Open(stream, PdfDocumentOpenMode.Import);
            openedPdfs[item.SourceFilePath] = sourceDoc;
        }

        int pageIndex = item.SourcePageNumber - 1;
        if (pageIndex < 0 || pageIndex >= sourceDoc.PageCount)
        {
            throw new InvalidOperationException(
                $"Page {item.SourcePageNumber} is out of range for '{item.SourceFileName}'.");
        }

        PdfPage sourcePage = sourceDoc.Pages[pageIndex];
        PdfPage addedPage = outputDoc.AddPage(sourcePage);

        if (item.RotationDegrees != 0)
        {
            addedPage.Rotate = PageItem.NormalizeRotation(addedPage.Rotate + item.RotationDegrees);
        }
    }

    private static void AppendImagePage(
        PdfDocument outputDoc,
        PageItem item,
        List<IDisposable> disposables,
        ImagePageSizeMode imagePageSizeMode,
        OutputQualityMode outputQualityMode)
    {
        (double targetWidth, double targetHeight) = item.GetTargetPageSize(imagePageSizeMode);

        Stream imageStream = OpenImageStreamForPdf(
            item,
            disposables,
            targetWidth,
            targetHeight,
            outputQualityMode);
        XImage xImage = XImage.FromStream(imageStream);
        disposables.Add(xImage);

        PdfPage page = outputDoc.AddPage();
        page.Width = XUnit.FromPoint(targetWidth);
        page.Height = XUnit.FromPoint(targetHeight);

        double drawX = 0;
        double drawY = 0;
        double drawWidth = targetWidth;
        double drawHeight = targetHeight;

        if (imagePageSizeMode != ImagePageSizeMode.Original &&
            item.WidthPoints > 0 &&
            item.HeightPoints > 0)
        {
            double scale = Math.Min(targetWidth / item.WidthPoints, targetHeight / item.HeightPoints);
            drawWidth = item.WidthPoints * scale;
            drawHeight = item.HeightPoints * scale;
            drawX = (targetWidth - drawWidth) / 2.0;
            drawY = (targetHeight - drawHeight) / 2.0;
        }

        using (XGraphics gfx = XGraphics.FromPdfPage(page))
        {
            gfx.DrawImage(xImage, drawX, drawY, drawWidth, drawHeight);
        }

        if (item.RotationDegrees != 0)
        {
            page.Rotate = item.RotationDegrees;
        }
    }

    private static Stream OpenImageStreamForPdf(
        PageItem item,
        List<IDisposable> disposables,
        double targetWidthPoints,
        double targetHeightPoints,
        OutputQualityMode outputQualityMode)
    {
        if (outputQualityMode != OutputQualityMode.Original)
        {
            return CreateCompressedImageStream(
                item,
                disposables,
                targetWidthPoints,
                targetHeightPoints,
                outputQualityMode);
        }

        string ext = Path.GetExtension(item.SourceFilePath);
        if (!ext.Equals(".tif", StringComparison.OrdinalIgnoreCase) &&
            !ext.Equals(".tiff", StringComparison.OrdinalIgnoreCase))
        {
            var fileStream = new FileStream(
                item.SourceFilePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            disposables.Add(fileStream);
            return fileStream;
        }

        // Extract the specific TIFF frame losslessly as PNG so multi-page TIFFs
        // and all TIFF compressions are embedded cleanly without degradation.
        using var tiffStream = new FileStream(
            item.SourceFilePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);

        var decoder = new TiffBitmapDecoder(
            tiffStream,
            BitmapCreateOptions.PreservePixelFormat,
            BitmapCacheOption.OnLoad);

        int frameIndex = item.SourcePageNumber - 1;
        if (frameIndex < 0 || frameIndex >= decoder.Frames.Count)
        {
            throw new InvalidOperationException(
                $"TIFF frame {item.SourcePageNumber} is out of range for '{item.SourceFileName}'.");
        }

        var pngStream = new MemoryStream();
        disposables.Add(pngStream);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(decoder.Frames[frameIndex]));
        encoder.Save(pngStream);
        pngStream.Position = 0;

        return pngStream;
    }

    private static MemoryStream CreateCompressedImageStream(
        PageItem item,
        List<IDisposable> disposables,
        double targetWidthPoints,
        double targetHeightPoints,
        OutputQualityMode outputQualityMode)
    {
        (int maxDpi, int jpegQuality) = outputQualityMode switch
        {
            OutputQualityMode.High => (200, 85),
            OutputQualityMode.Medium => (150, 75),
            OutputQualityMode.Compact => (100, 60),
            _ => (300, 95)
        };

        using var sourceStream = new FileStream(
            item.SourceFilePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);

        var decoder = BitmapDecoder.Create(
            sourceStream,
            BitmapCreateOptions.PreservePixelFormat,
            BitmapCacheOption.OnLoad);

        int frameIndex = item.SourcePageNumber - 1;
        if (frameIndex < 0 || frameIndex >= decoder.Frames.Count)
        {
            throw new InvalidOperationException(
                $"Image frame {item.SourcePageNumber} is out of range for '{item.SourceFileName}'.");
        }

        BitmapSource frame = decoder.Frames[frameIndex];

        int maxPixelWidth = Math.Max(1, (int)Math.Round((targetWidthPoints / 72.0) * maxDpi));
        int maxPixelHeight = Math.Max(1, (int)Math.Round((targetHeightPoints / 72.0) * maxDpi));

        double scaleX = (double)maxPixelWidth / frame.PixelWidth;
        double scaleY = (double)maxPixelHeight / frame.PixelHeight;
        double scale = Math.Min(1.0, Math.Min(scaleX, scaleY));

        if (scale < 1.0)
        {
            frame = new TransformedBitmap(frame, new ScaleTransform(scale, scale));
        }

        // Composite transparent images onto white so JPEG encoding does not turn alpha black.
        if (HasAlphaChannel(frame.Format))
        {
            var visual = new DrawingVisual();
            using (DrawingContext dc = visual.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, frame.PixelWidth, frame.PixelHeight));
                dc.DrawImage(frame, new Rect(0, 0, frame.PixelWidth, frame.PixelHeight));
            }

            var rtb = new RenderTargetBitmap(
                frame.PixelWidth,
                frame.PixelHeight,
                96,
                96,
                PixelFormats.Pbgra32);
            rtb.Render(visual);
            frame = rtb;
        }

        var jpegStream = new MemoryStream();
        disposables.Add(jpegStream);

        var encoder = new JpegBitmapEncoder
        {
            QualityLevel = jpegQuality
        };
        encoder.Frames.Add(BitmapFrame.Create(frame));
        encoder.Save(jpegStream);
        jpegStream.Position = 0;

        return jpegStream;
    }

    private static bool HasAlphaChannel(PixelFormat format)
    {
        return format == PixelFormats.Bgra32
            || format == PixelFormats.Pbgra32
            || format == PixelFormats.Rgba64
            || format == PixelFormats.Prgba64
            || format == PixelFormats.Rgba128Float
            || format == PixelFormats.Prgba128Float
            || format == PixelFormats.Indexed8;
    }

    private static void EnsureNotSourceFile(string sourcePath, string fullOutputPath, string displayName)
    {
        string fullSourcePath = Path.GetFullPath(sourcePath);
        if (string.Equals(fullSourcePath, fullOutputPath, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Cannot overwrite the loaded source file '{displayName}'. Choose a different output filename.");
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Best-effort cleanup of temporary file.
        }
    }
}
