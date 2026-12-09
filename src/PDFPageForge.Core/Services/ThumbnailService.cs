using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Docnet.Core;
using Docnet.Core.Models;
using PDFPageForge.Core.Interfaces;
using PDFPageForge.Core.Models;

namespace PDFPageForge.Core.Services;

public sealed class ThumbnailService : IThumbnailService
{
    // PDFium is not guaranteed to be thread-safe across concurrent document opens/renders.
    private static readonly SemaphoreSlim PdfiumSemaphore = new(1, 1);

    public async Task<BitmapSource?> RenderThumbnailAsync(
        PageItem page,
        int maxWidth = 180,
        int maxHeight = 220,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(page);

        if (page.SourceType == SourceDocumentType.Pdf)
        {
            await PdfiumSemaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                return await Task.Run(
                    () => RenderPdfThumbnail(page, maxWidth, maxHeight, cancellationToken),
                    cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                PdfiumSemaphore.Release();
            }
        }

        return await Task.Run(
            () => RenderImageThumbnail(page, maxWidth, maxHeight, cancellationToken),
            cancellationToken).ConfigureAwait(false);
    }

    private static BitmapSource? RenderPdfThumbnail(
        PageItem page,
        int maxWidth,
        int maxHeight,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!File.Exists(page.SourceFilePath))
        {
            return null;
        }

        // Render at 1.5x for crisp display on standard and high-DPI screens.
        int targetWidth = Math.Max(64, (int)(maxWidth * 1.5));
        int targetHeight = Math.Max(64, (int)(maxHeight * 1.5));

        using var docReader = DocLib.Instance.GetDocReader(
            page.SourceFilePath,
            new PageDimensions(targetWidth, targetHeight));

        int pageIndex = page.SourcePageNumber - 1;
        if (pageIndex < 0 || pageIndex >= docReader.GetPageCount())
        {
            return null;
        }

        using var pageReader = docReader.GetPageReader(pageIndex);
        int width = pageReader.GetPageWidth();
        int height = pageReader.GetPageHeight();
        byte[] rawBytes = pageReader.GetImage();

        if (width <= 0 || height <= 0 || rawBytes.Length < width * height * 4)
        {
            return null;
        }

        // Composite onto white paper background so transparent PDFs render cleanly.
        CompositeOverWhite(rawBytes);

        var bitmap = BitmapSource.Create(
            width,
            height,
            96,
            96,
            PixelFormats.Bgra32,
            null,
            rawBytes,
            width * 4);

        bitmap.Freeze();
        return bitmap;
    }

    private static BitmapSource? RenderImageThumbnail(
        PageItem page,
        int maxWidth,
        int maxHeight,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!File.Exists(page.SourceFilePath))
        {
            return null;
        }

        using var stream = new FileStream(
            page.SourceFilePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);

        var decoder = BitmapDecoder.Create(
            stream,
            BitmapCreateOptions.PreservePixelFormat,
            BitmapCacheOption.OnLoad);

        int frameIndex = page.SourcePageNumber - 1;
        if (frameIndex < 0 || frameIndex >= decoder.Frames.Count)
        {
            return null;
        }

        BitmapFrame frame = decoder.Frames[frameIndex];
        double scaleX = (maxWidth * 1.5) / frame.PixelWidth;
        double scaleY = (maxHeight * 1.5) / frame.PixelHeight;
        double scale = Math.Min(1.0, Math.Min(scaleX, scaleY));

        BitmapSource result = scale < 1.0
            ? new TransformedBitmap(frame, new ScaleTransform(scale, scale))
            : frame;

        result.Freeze();
        return result;
    }

    private static void CompositeOverWhite(byte[] bgraBytes)
    {
        for (int i = 0; i <= bgraBytes.Length - 4; i += 4)
        {
            byte alpha = bgraBytes[i + 3];
            if (alpha == 255)
            {
                continue;
            }

            if (alpha == 0)
            {
                bgraBytes[i] = 255;
                bgraBytes[i + 1] = 255;
                bgraBytes[i + 2] = 255;
                bgraBytes[i + 3] = 255;
            }
            else
            {
                int invAlpha = 255 - alpha;
                bgraBytes[i] = (byte)((bgraBytes[i] * alpha + 255 * invAlpha) / 255);
                bgraBytes[i + 1] = (byte)((bgraBytes[i + 1] * alpha + 255 * invAlpha) / 255);
                bgraBytes[i + 2] = (byte)((bgraBytes[i + 2] * alpha + 255 * invAlpha) / 255);
                bgraBytes[i + 3] = 255;
            }
        }
    }
}
