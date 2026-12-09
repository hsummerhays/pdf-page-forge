using System.IO;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace PDFPageForge.Tests;

internal sealed class TestWorkspace : IDisposable
{
    static TestWorkspace()
    {
        GlobalFontSettings.UseWindowsFontsUnderWindows = true;
    }

    public string RootDirectory { get; }

    public TestWorkspace()
    {
        RootDirectory = Path.Combine(
            Path.GetTempPath(),
            "PDFPageForge.Tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(RootDirectory);
    }

    public string CreateSyntheticPdf(
        string fileName,
        params (double WidthPoints, double HeightPoints, string TextMarker)[] pages)
    {
        string path = Path.Combine(RootDirectory, fileName);
        using var document = new PdfDocument();

        foreach ((double width, double height, string marker) in pages)
        {
            PdfPage page = document.AddPage();
            page.Width = XUnit.FromPoint(width);
            page.Height = XUnit.FromPoint(height);

            using XGraphics gfx = XGraphics.FromPdfPage(page);
            var font = new XFont("Arial", 14, XFontStyleEx.Regular);
            gfx.DrawString(marker, font, XBrushes.Black, new XPoint(40, 60));
        }

        document.Save(path);
        return path;
    }

    public string CreateSyntheticImage(
        string fileName,
        int pixelWidth,
        int pixelHeight,
        double dpiX = 96.0,
        double dpiY = 96.0,
        Color? fillColor = null)
    {
        string path = Path.Combine(RootDirectory, fileName);
        BitmapSource frame = CreateBitmap(pixelWidth, pixelHeight, dpiX, dpiY, fillColor ?? Colors.SteelBlue);

        string ext = Path.GetExtension(fileName).ToLowerInvariant();
        BitmapEncoder encoder = ext switch
        {
            ".png" => new PngBitmapEncoder(),
            ".jpg" or ".jpeg" => new JpegBitmapEncoder { QualityLevel = 90 },
            ".bmp" => new BmpBitmapEncoder(),
            ".tif" or ".tiff" => new TiffBitmapEncoder(),
            _ => throw new NotSupportedException($"Unsupported test image extension: {ext}")
        };

        encoder.Frames.Add(BitmapFrame.Create(frame));
        using var stream = File.Create(path);
        encoder.Save(stream);
        return path;
    }

    public string CreateMultiPageTiff(string fileName, int frameCount, int pixelWidth = 200, int pixelHeight = 150)
    {
        string path = Path.Combine(RootDirectory, fileName);
        var encoder = new TiffBitmapEncoder();

        Color[] palette = [Colors.Crimson, Colors.ForestGreen, Colors.RoyalBlue, Colors.Goldenrod];
        for (int i = 0; i < frameCount; i++)
        {
            BitmapSource frame = CreateBitmap(pixelWidth, pixelHeight, 100.0, 100.0, palette[i % palette.Length]);
            encoder.Frames.Add(BitmapFrame.Create(frame));
        }

        using var stream = File.Create(path);
        encoder.Save(stream);
        return path;
    }

    public string CreateCorruptedFile(string fileName, string content = "not a valid document")
    {
        string path = Path.Combine(RootDirectory, fileName);
        File.WriteAllText(path, content, Encoding.UTF8);
        return path;
    }

    public string CreateEmptyFile(string fileName)
    {
        string path = Path.Combine(RootDirectory, fileName);
        File.WriteAllBytes(path, []);
        return path;
    }

    public static string ExtractRawPageContentText(PdfPage page)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < page.Contents.Elements.Count; i++)
        {
            PdfDictionary.PdfStream? stream = page.Contents.Elements.GetDictionary(i)?.Stream;
            if (stream?.Value is not null)
            {
                sb.Append(Encoding.Latin1.GetString(stream.Value));
            }
        }
        return sb.ToString();
    }

    public static PdfDocument OpenPdfForInspection(string path) =>
        PdfReader.Open(path, PdfDocumentOpenMode.Import);

    private static BitmapSource CreateBitmap(
        int width,
        int height,
        double dpiX,
        double dpiY,
        Color color)
    {
        int stride = width * 4;
        byte[] pixels = new byte[height * stride];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = color.B;
            pixels[i + 1] = color.G;
            pixels[i + 2] = color.R;
            pixels[i + 3] = 255;
        }

        var bitmap = BitmapSource.Create(
            width,
            height,
            dpiX,
            dpiY,
            PixelFormats.Bgra32,
            null,
            pixels,
            stride);
        bitmap.Freeze();
        return bitmap;
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(RootDirectory))
            {
                Directory.Delete(RootDirectory, recursive: true);
            }
        }
        catch
        {
            // Ignore cleanup errors in temp directory.
        }
    }
}
