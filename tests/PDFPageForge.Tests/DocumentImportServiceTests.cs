using System.IO;
using PDFPageForge.Core.Models;
using PDFPageForge.Core.Services;

namespace PDFPageForge.Tests;

public sealed class DocumentImportServiceTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private readonly DocumentImportService _sut = new();

    [Theory]
    [InlineData("sample.pdf", true)]
    [InlineData("photo.PNG", true)]
    [InlineData("photo.jpg", true)]
    [InlineData("photo.JPEG", true)]
    [InlineData("bitmap.bmp", true)]
    [InlineData("scan.tif", true)]
    [InlineData("scan.tiff", true)]
    [InlineData("notes.txt", false)]
    [InlineData("archive.zip", false)]
    [InlineData("", false)]
    public void IsSupportedFile_ChecksExtensionsCorrectly(string fileName, bool expected)
    {
        Assert.Equal(expected, _sut.IsSupportedFile(fileName));
    }

    [Fact]
    public async Task ImportFilesAsync_ImportsAllSupportedFormatsAndEnumeratesPages()
    {
        string pdfPath = _workspace.CreateSyntheticPdf(
            "multi.pdf",
            (612, 792, "PDF-P1"),
            (595, 842, "PDF-P2"),
            (792, 612, "PDF-P3"));
        string pngPath = _workspace.CreateSyntheticImage("img.png", 300, 150, dpiX: 150, dpiY: 150);
        string jpgPath = _workspace.CreateSyntheticImage("img.jpg", 200, 100);
        string bmpPath = _workspace.CreateSyntheticImage("img.bmp", 100, 200);
        string tiffPath = _workspace.CreateMultiPageTiff("scan.tiff", frameCount: 3);

        ImportResult result = await _sut.ImportFilesAsync([pdfPath, pngPath, jpgPath, bmpPath, tiffPath]);

        Assert.False(result.HasErrors);
        Assert.Equal(5, result.Documents.Count);
        Assert.Equal(9, result.Pages.Count); // 3 PDF + 1 PNG + 1 JPG + 1 BMP + 3 TIFF

        // Verify PDF page enumeration & dimensions
        List<PageItem> pdfPages = result.Pages.Where(p => p.SourceFileName == "multi.pdf").ToList();
        Assert.Equal([1, 2, 3], pdfPages.Select(p => p.SourcePageNumber));
        Assert.Equal(612, pdfPages[0].WidthPoints, 1);
        Assert.Equal(792, pdfPages[0].HeightPoints, 1);
        Assert.Equal(595, pdfPages[1].WidthPoints, 1);
        Assert.Equal(842, pdfPages[1].HeightPoints, 1);

        // Verify PNG DPI-based dimensions: 300px @ 150 DPI = 2 in = 144 pt
        PageItem pngPage = result.Pages.Single(p => p.SourceFileName == "img.png");
        Assert.Equal(144, pngPage.WidthPoints, 1);
        Assert.Equal(72, pngPage.HeightPoints, 1);

        // Verify multi-page TIFF frame enumeration
        List<PageItem> tiffPages = result.Pages.Where(p => p.SourceFileName == "scan.tiff").ToList();
        Assert.Equal([1, 2, 3], tiffPages.Select(p => p.SourcePageNumber));
    }

    [Fact]
    public async Task ImportFilesAsync_HandlesInvalidMissingEmptyAndCorruptedFilesGracefully()
    {
        string validPdf = _workspace.CreateSyntheticPdf("valid.pdf", (612, 792, "VALID"));
        string missing = Path.Combine(_workspace.RootDirectory, "does_not_exist.pdf");
        string unsupported = _workspace.CreateCorruptedFile("readme.txt", "hello");
        string emptyPdf = _workspace.CreateEmptyFile("empty.pdf");
        string corruptPdf = _workspace.CreateCorruptedFile("corrupt.pdf", "not a pdf");
        string corruptPng = _workspace.CreateCorruptedFile("corrupt.png", "not a png");

        ImportResult result = await _sut.ImportFilesAsync(
            [validPdf, missing, unsupported, emptyPdf, corruptPdf, corruptPng]);

        Assert.Single(result.Documents);
        Assert.Single(result.Pages);
        Assert.Equal(5, result.Errors.Count);
        Assert.Contains(result.Errors, e => e.FileName == "does_not_exist.pdf");
        Assert.Contains(result.Errors, e => e.FileName == "readme.txt");
        Assert.Contains(result.Errors, e => e.FileName == "empty.pdf");
        Assert.Contains(result.Errors, e => e.FileName == "corrupt.pdf");
        Assert.Contains(result.Errors, e => e.FileName == "corrupt.png");
    }

    public void Dispose() => _workspace.Dispose();
}
