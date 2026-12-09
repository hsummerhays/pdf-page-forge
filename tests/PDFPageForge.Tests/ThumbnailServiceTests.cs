using System.Windows.Media.Imaging;
using PDFPageForge.Core.Models;
using PDFPageForge.Core.Services;

namespace PDFPageForge.Tests;

public sealed class ThumbnailServiceTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private readonly DocumentImportService _importer = new();
    private readonly ThumbnailService _sut = new();

    [Fact]
    public async Task RenderThumbnailAsync_RendersFrozenBitmapsForPdfAndImages()
    {
        string pdfPath = _workspace.CreateSyntheticPdf("doc.pdf", (612, 792, "THUMB-TEST"));
        string pngPath = _workspace.CreateSyntheticImage("pic.png", 400, 300);
        string tiffPath = _workspace.CreateMultiPageTiff("frames.tiff", frameCount: 2, pixelWidth: 300, pixelHeight: 200);

        ImportResult imported = await _importer.ImportFilesAsync([pdfPath, pngPath, tiffPath]);
        Assert.Equal(4, imported.Pages.Count);

        foreach (PageItem page in imported.Pages)
        {
            BitmapSource? thumb = await _sut.RenderThumbnailAsync(page, maxWidth: 160, maxHeight: 200);
            Assert.NotNull(thumb);
            Assert.True(thumb.IsFrozen);
            Assert.True(thumb.PixelWidth > 0);
            Assert.True(thumb.PixelHeight > 0);
        }
    }

    public void Dispose() => _workspace.Dispose();
}
