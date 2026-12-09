using System.IO;
using System.Security.Cryptography;
using PDFPageForge.Core.Models;
using PDFPageForge.Core.Services;
using PdfSharp.Pdf;

namespace PDFPageForge.Tests;

public sealed class PdfExportServiceTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private readonly DocumentImportService _importer = new();
    private readonly PdfExportService _sut = new();

    [Fact]
    public async Task ExportAsync_CombinesPdfsAndImages_PreservesOrderTextDimensionsAndRotation()
    {
        string pdfA = _workspace.CreateSyntheticPdf(
            "a.pdf",
            (612, 792, "ALPHA-PAGE-1"),
            (595, 842, "ALPHA-PAGE-2"));
        string pngPath = _workspace.CreateSyntheticImage("photo.png", 360, 180, dpiX: 72, dpiY: 72);
        string tiffPath = _workspace.CreateMultiPageTiff("multi.tiff", frameCount: 2, pixelWidth: 200, pixelHeight: 100);

        ImportResult imported = await _importer.ImportFilesAsync([pdfA, pngPath, tiffPath]);
        Assert.Equal(5, imported.Pages.Count);

        // Reorder: TIFF page 2, PDF page 2 (rotated 90°), PNG, PDF page 1 (exclude TIFF page 1)
        PageItem tiffPage2 = imported.Pages[4];
        PageItem pdfPage2 = imported.Pages[1];
        pdfPage2.RotationDegrees = 90;
        PageItem pngPage = imported.Pages[2];
        PageItem pdfPage1 = imported.Pages[0];

        string outputPath = Path.Combine(_workspace.RootDirectory, "combined.pdf");
        PdfExportResult exportResult = await _sut.ExportAsync([tiffPage2, pdfPage2, pngPage, pdfPage1], outputPath);

        Assert.Equal(4, exportResult.ExportedPageCount);
        Assert.True(File.Exists(outputPath));
        Assert.True(exportResult.OutputFileSizeBytes > 0);

        using PdfDocument outputDoc = TestWorkspace.OpenPdfForInspection(outputPath);
        Assert.Equal(4, outputDoc.PageCount);

        // Page 0: TIFF frame 2 (200x100 @ 100 DPI -> 144x72 pt)
        Assert.Equal(144, outputDoc.Pages[0].Width.Point, 1);
        Assert.Equal(72, outputDoc.Pages[0].Height.Point, 1);

        // Page 1: PDF page 2 with preserved text, dimensions, and 90° rotation
        Assert.Equal(595, outputDoc.Pages[1].Width.Point, 1);
        Assert.Equal(842, outputDoc.Pages[1].Height.Point, 1);
        Assert.Equal(90, outputDoc.Pages[1].Rotate);
        string page1Content = TestWorkspace.ExtractRawPageContentText(outputDoc.Pages[1]);
        Assert.Contains("ALPHA-PAGE-2", page1Content);

        // Page 2: PNG (360x180 @ ~72 DPI -> ~360x180 pt; PNG stores DPI as integer pixels/meter)
        Assert.InRange(outputDoc.Pages[2].Width.Point, 359.5, 360.5);
        Assert.InRange(outputDoc.Pages[2].Height.Point, 179.5, 180.5);

        // Page 3: PDF page 1 with preserved text & dimensions
        Assert.Equal(612, outputDoc.Pages[3].Width.Point, 1);
        Assert.Equal(792, outputDoc.Pages[3].Height.Point, 1);
        string page3Content = TestWorkspace.ExtractRawPageContentText(outputDoc.Pages[3]);
        Assert.Contains("ALPHA-PAGE-1", page3Content);
    }

    [Fact]
    public async Task ExportAsync_ProtectsOriginalSourceFilesFromOverwriteAndModification()
    {
        string pdfPath = _workspace.CreateSyntheticPdf("source.pdf", (612, 792, "SOURCE-ORIGINAL"));
        byte[] originalHash = SHA256.HashData(await File.ReadAllBytesAsync(pdfPath));

        ImportResult imported = await _importer.ImportFilesAsync([pdfPath]);
        PageItem page = Assert.Single(imported.Pages);

        // Attempting to export directly over a loaded source file must throw.
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.ExportAsync([page], pdfPath));

        // Exporting to a new file must leave the source file byte-for-byte identical.
        string outPath = Path.Combine(_workspace.RootDirectory, "output.pdf");
        await _sut.ExportAsync([page], outPath);

        byte[] afterHash = SHA256.HashData(await File.ReadAllBytesAsync(pdfPath));
        Assert.Equal(originalHash, afterHash);
    }

    [Fact]
    public async Task ExportAsync_ProtectsUncheckedWorkspaceSourceFilesFromOverwrite()
    {
        string uncheckedPdf = _workspace.CreateSyntheticPdf("unchecked_source.pdf", (612, 792, "UNCHECKED"));
        string includedPdf = _workspace.CreateSyntheticPdf("included_source.pdf", (612, 792, "INCLUDED"));

        ImportResult imported = await _importer.ImportFilesAsync([uncheckedPdf, includedPdf]);
        PageItem includedPage = imported.Pages.Single(p => p.SourceFileName == "included_source.pdf");

        // Even though only includedPage is passed for export, uncheckedPdf is in protectedSourcePaths.
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.ExportAsync(
                [includedPage],
                uncheckedPdf,
                protectedSourcePaths: [uncheckedPdf, includedPdf]));
    }

    [Fact]
    public async Task ExportAsync_AppliesImagePageSizeWithAutoOrientation_AndLeavesPdfPagesUnchanged()
    {
        string portraitImg = _workspace.CreateSyntheticImage("portrait.png", 100, 200, dpiX: 72, dpiY: 72);
        string landscapeImg = _workspace.CreateSyntheticImage("landscape.png", 300, 150, dpiX: 72, dpiY: 72);
        string pdfPath = _workspace.CreateSyntheticPdf("custom_pdf.pdf", (500, 700, "KEEP-SIZE"));

        ImportResult imported = await _importer.ImportFilesAsync([portraitImg, landscapeImg, pdfPath]);
        Assert.Equal(3, imported.Pages.Count);

        string letterOut = Path.Combine(_workspace.RootDirectory, "letter_out.pdf");
        await _sut.ExportAsync(imported.Pages, letterOut, imagePageSizeMode: ImagePageSizeMode.Letter);

        using (PdfDocument letterDoc = TestWorkspace.OpenPdfForInspection(letterOut))
        {
            // Portrait image -> Portrait US Letter (612 x 792)
            Assert.Equal(612, letterDoc.Pages[0].Width.Point, 1);
            Assert.Equal(792, letterDoc.Pages[0].Height.Point, 1);

            // Landscape image -> Landscape US Letter (792 x 612)
            Assert.Equal(792, letterDoc.Pages[1].Width.Point, 1);
            Assert.Equal(612, letterDoc.Pages[1].Height.Point, 1);

            // PDF page -> Keeps original 500 x 700
            Assert.Equal(500, letterDoc.Pages[2].Width.Point, 1);
            Assert.Equal(700, letterDoc.Pages[2].Height.Point, 1);
        }

        string a4Out = Path.Combine(_workspace.RootDirectory, "a4_out.pdf");
        await _sut.ExportAsync(imported.Pages, a4Out, imagePageSizeMode: ImagePageSizeMode.A4);

        using (PdfDocument a4Doc = TestWorkspace.OpenPdfForInspection(a4Out))
        {
            // Portrait image -> Portrait A4 (~595.3 x 841.9)
            Assert.InRange(a4Doc.Pages[0].Width.Point, 594.5, 596.0);
            Assert.InRange(a4Doc.Pages[0].Height.Point, 841.0, 842.5);

            // Landscape image -> Landscape A4 (~841.9 x 595.3)
            Assert.InRange(a4Doc.Pages[1].Width.Point, 841.0, 842.5);
            Assert.InRange(a4Doc.Pages[1].Height.Point, 594.5, 596.0);
        }
    }

    [Fact]
    public async Task ExportAsync_OutputQualityCompact_SignificantlyReducesFileSizeAndPreservesPdfPages()
    {
        string scanPng = _workspace.CreateTexturedPng("phone_scan.png", 1600, 2000, dpiX: 72, dpiY: 72);
        string pdfPath = _workspace.CreateSyntheticPdf("vector.pdf", (612, 792, "KEEP-VECTOR-TEXT"));

        ImportResult imported = await _importer.ImportFilesAsync([scanPng, pdfPath]);
        Assert.Equal(2, imported.Pages.Count);

        string originalOut = Path.Combine(_workspace.RootDirectory, "original_quality.pdf");
        PdfExportResult originalResult = await _sut.ExportAsync(
            imported.Pages,
            originalOut,
            imagePageSizeMode: ImagePageSizeMode.Letter,
            outputQualityMode: OutputQualityMode.Original);

        string compactOut = Path.Combine(_workspace.RootDirectory, "compact_quality.pdf");
        PdfExportResult compactResult = await _sut.ExportAsync(
            imported.Pages,
            compactOut,
            imagePageSizeMode: ImagePageSizeMode.Letter,
            outputQualityMode: OutputQualityMode.Compact);

        Assert.True(compactResult.OutputFileSizeBytes < originalResult.OutputFileSizeBytes / 3);

        using PdfDocument compactDoc = TestWorkspace.OpenPdfForInspection(compactOut);
        Assert.Equal(2, compactDoc.PageCount);
        Assert.Contains("KEEP-VECTOR-TEXT", TestWorkspace.ExtractRawPageContentText(compactDoc.Pages[1]));
    }

    public void Dispose() => _workspace.Dispose();
}
