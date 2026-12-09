using System.IO;
using PDFPageForge.App.Services;
using PDFPageForge.App.ViewModels;
using PDFPageForge.Core.Models;
using PDFPageForge.Core.Services;
using PdfSharp.Pdf;

namespace PDFPageForge.Tests;

public sealed class MainWindowViewModelTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private readonly FakeDialogService _dialogService = new();
    private readonly MainWindowViewModel _sut;

    public MainWindowViewModelTests()
    {
        _sut = new MainWindowViewModel(
            new DocumentImportService(),
            new PdfExportService(),
            new ThumbnailService(),
            _dialogService);
    }

    [Fact]
    public async Task SelectionReorderingRotationAndExport_WorkEndToEnd()
    {
        string pdfPath = _workspace.CreateSyntheticPdf(
            "sample.pdf",
            (612, 792, "ONE"),
            (612, 792, "TWO"),
            (612, 792, "THREE"));
        string pngPath = _workspace.CreateSyntheticImage("image.png", 144, 144, dpiX: 72, dpiY: 72);

        _dialogService.FilesToOpen = [pdfPath, pngPath];
        await _sut.AddFilesCommand.ExecuteAsync(null);

        Assert.Equal(2, _sut.SourceFileCount);
        Assert.Equal(4, _sut.TotalPageCount);
        Assert.Equal(4, _sut.SelectedPageCount);
        Assert.All(_sut.Pages, p => Assert.True(p.IsIncluded));

        // Deselect all, then select all
        _sut.DeselectAllCommand.Execute(null);
        Assert.Equal(0, _sut.SelectedPageCount);
        Assert.False(_sut.SavePdfCommand.CanExecute(null));

        _sut.SelectAllCommand.Execute(null);
        Assert.Equal(4, _sut.SelectedPageCount);

        // Exclude page 2 (index 1)
        _sut.Pages[1].IsIncluded = false;
        Assert.Equal(3, _sut.SelectedPageCount);
        Assert.Equal("#1", _sut.Pages[0].OutputPositionDisplay);
        Assert.Equal("Excluded", _sut.Pages[1].OutputPositionDisplay);
        Assert.Equal("#2", _sut.Pages[2].OutputPositionDisplay);
        Assert.Equal("#3", _sut.Pages[3].OutputPositionDisplay);

        // Highlight page 3 (index 2) and move it up twice -> moves to index 0
        _sut.Pages[2].IsHighlighted = true;
        _sut.MoveUpCommand.Execute(null);
        _sut.MoveUpCommand.Execute(null);
        Assert.Equal(3, _sut.Pages[0].SourcePageNumber);

        // Rotate highlighted page clockwise and counterclockwise
        _sut.RotateRightCommand.Execute(null);
        Assert.Equal(90, _sut.Pages[0].RotationDegrees);
        _sut.RotateLeftCommand.Execute(null);
        _sut.RotateLeftCommand.Execute(null);
        Assert.Equal(270, _sut.Pages[0].RotationDegrees);

        // Export combined PDF (excludes unchecked page 2)
        string outPath = Path.Combine(_workspace.RootDirectory, "vm_combined.pdf");
        _dialogService.SavePath = outPath;
        _sut.OpenAfterSave = false;
        await _sut.SavePdfCommand.ExecuteAsync(null);

        Assert.True(File.Exists(outPath));
        using PdfDocument outDoc = TestWorkspace.OpenPdfForInspection(outPath);
        Assert.Equal(3, outDoc.PageCount);
        Assert.Contains("THREE", TestWorkspace.ExtractRawPageContentText(outDoc.Pages[0]));
        Assert.Equal(270, outDoc.Pages[0].Rotate);
        Assert.Contains("ONE", TestWorkspace.ExtractRawPageContentText(outDoc.Pages[1]));
    }

    [Fact]
    public async Task RemoveHighlightedAndClearWorkspace_UpdateCountsAndState()
    {
        string pdfPath = _workspace.CreateSyntheticPdf(
            "doc.pdf",
            (612, 792, "P1"),
            (612, 792, "P2"));

        await _sut.ImportDroppedFilesAsync([pdfPath]);
        Assert.Equal(2, _sut.TotalPageCount);

        _sut.Pages[0].IsHighlighted = true;
        _sut.RemoveHighlightedCommand.Execute(null);

        Assert.Equal(1, _sut.TotalPageCount);
        Assert.Equal(2, _sut.Pages[0].SourcePageNumber);

        _dialogService.ConfirmResult = true;
        _sut.ClearWorkspaceCommand.Execute(null);

        Assert.Equal(0, _sut.TotalPageCount);
        Assert.Equal(0, _sut.SourceFileCount);
        Assert.True(_sut.IsEmpty);
    }

    [Fact]
    public async Task SavePdfAsync_ProtectsLoadedSourceFileEvenWhenAllItsPagesAreUnchecked()
    {
        string uncheckedSource = _workspace.CreateSyntheticPdf("source_a.pdf", (612, 792, "A1"));
        string includedSource = _workspace.CreateSyntheticPdf("source_b.pdf", (612, 792, "B1"));

        await _sut.ImportDroppedFilesAsync([uncheckedSource, includedSource]);
        Assert.Equal(2, _sut.TotalPageCount);

        // Uncheck all pages from source_a.pdf
        _sut.Pages[0].IsIncluded = false;

        // Attempt to save over source_a.pdf
        _dialogService.SavePath = uncheckedSource;
        _sut.OpenAfterSave = false;
        await _sut.SavePdfCommand.ExecuteAsync(null);

        Assert.NotEmpty(_dialogService.Errors);
        Assert.Contains("Cannot overwrite the loaded source file", _dialogService.Errors[0]);
    }

    [Fact]
    public async Task MovePage_IsIgnoredWhileBusy_AndDisposeDuringThumbnailRenderingIsSafe()
    {
        string pdfPath = _workspace.CreateSyntheticPdf(
            "busy.pdf",
            (612, 792, "P1"),
            (612, 792, "P2"),
            (612, 792, "P3"));

        await _sut.ImportDroppedFilesAsync([pdfPath]);
        _sut.IsBusy = true;
        _sut.MovePage(0, 2);
        Assert.Equal(1, _sut.Pages[0].SourcePageNumber);

        _sut.IsBusy = false;
        _sut.MovePage(0, 2);
        Assert.Equal(2, _sut.Pages[0].SourcePageNumber);

        // Dispose immediately while background thumbnails may still be running
        _sut.Dispose();
    }

    [Fact]
    public async Task ImagePageSizeMode_DefaultsToOriginal_UpdatesDimensions_AndExportsSelectedSize()
    {
        string landscapeImg = _workspace.CreateSyntheticImage("wide.png", 400, 200, dpiX: 72, dpiY: 72);
        await _sut.ImportDroppedFilesAsync([landscapeImg]);

        Assert.Equal(ImagePageSizeMode.Original, _sut.ImagePageSizeMode);
        Assert.Contains("400 × 200 pt", _sut.Pages[0].FormattedDimensions);

        _sut.ImagePageSizeMode = ImagePageSizeMode.Letter;
        Assert.Contains("792 × 612 pt", _sut.Pages[0].FormattedDimensions);

        string outPath = Path.Combine(_workspace.RootDirectory, "vm_letter.pdf");
        _dialogService.SavePath = outPath;
        _sut.OpenAfterSave = false;
        await _sut.SavePdfCommand.ExecuteAsync(null);

        using PdfDocument outDoc = TestWorkspace.OpenPdfForInspection(outPath);
        Assert.Equal(792, outDoc.Pages[0].Width.Point, 1);
        Assert.Equal(612, outDoc.Pages[0].Height.Point, 1);
    }

    [Fact]
    public async Task OutputQualityMode_DefaultsToOriginal_AndAppliesSelectedQualityOnExport()
    {
        string scanPng = _workspace.CreateTexturedPng("scan.png", 1400, 1800, dpiX: 72, dpiY: 72);
        await _sut.ImportDroppedFilesAsync([scanPng]);

        Assert.Equal(OutputQualityMode.Original, _sut.OutputQualityMode);

        string originalOut = Path.Combine(_workspace.RootDirectory, "vm_original.pdf");
        _dialogService.SavePath = originalOut;
        _sut.OpenAfterSave = false;
        await _sut.SavePdfCommand.ExecuteAsync(null);

        _sut.ImagePageSizeMode = ImagePageSizeMode.Letter;
        _sut.OutputQualityMode = OutputQualityMode.Compact;
        string compactOut = Path.Combine(_workspace.RootDirectory, "vm_compact.pdf");
        _dialogService.SavePath = compactOut;
        await _sut.SavePdfCommand.ExecuteAsync(null);

        Assert.True(new FileInfo(compactOut).Length < new FileInfo(originalOut).Length / 3);
    }

    public void Dispose()
    {
        _sut.Dispose();
        _workspace.Dispose();
    }

    private sealed class FakeDialogService : IDialogService
    {
        public IReadOnlyList<string>? FilesToOpen { get; set; }
        public string? SavePath { get; set; }
        public bool ConfirmResult { get; set; } = true;
        public List<string> Warnings { get; } = [];
        public List<string> Errors { get; } = [];

        public IReadOnlyList<string>? ShowOpenFilesDialog(string filter) => FilesToOpen;
        public string? ShowSavePdfDialog(string defaultFileName) => SavePath;
        public void ShowError(string title, string message) => Errors.Add($"{title}: {message}");
        public void ShowWarning(string title, string message) => Warnings.Add($"{title}: {message}");
        public bool Confirm(string title, string message) => ConfirmResult;
        public void OpenFileWithDefaultApp(string filePath) { }
    }
}
