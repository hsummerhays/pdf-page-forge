using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PDFPageForge.App.Services;
using PDFPageForge.Core.Interfaces;
using PDFPageForge.Core.Models;

namespace PDFPageForge.App.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private const string OpenFileFilter =
        "Supported Files (*.pdf;*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff)|*.pdf;*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff|" +
        "PDF Documents (*.pdf)|*.pdf|" +
        "Images (*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff)|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff";

    private readonly IDocumentImportService _importService;
    private readonly IPdfExportService _exportService;
    private readonly IThumbnailService _thumbnailService;
    private readonly IDialogService _dialogService;
    private readonly SemaphoreSlim _thumbnailConcurrency = new(3, 3);
    private CancellationTokenSource _thumbnailCts = new();
    private bool _isBulkUpdating;
    private bool _disposed;

    public MainWindowViewModel(
        IDocumentImportService importService,
        IPdfExportService exportService,
        IThumbnailService thumbnailService,
        IDialogService dialogService)
    {
        _importService = importService ?? throw new ArgumentNullException(nameof(importService));
        _exportService = exportService ?? throw new ArgumentNullException(nameof(exportService));
        _thumbnailService = thumbnailService ?? throw new ArgumentNullException(nameof(thumbnailService));
        _dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));

        Pages.CollectionChanged += OnPagesCollectionChanged;
    }

    public ObservableCollection<PageItemViewModel> Pages { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    [NotifyCanExecuteChangedFor(nameof(AddFilesCommand))]
    [NotifyCanExecuteChangedFor(nameof(SelectAllCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeselectAllCommand))]
    [NotifyCanExecuteChangedFor(nameof(RemoveHighlightedCommand))]
    [NotifyCanExecuteChangedFor(nameof(ClearWorkspaceCommand))]
    [NotifyCanExecuteChangedFor(nameof(MoveUpCommand))]
    [NotifyCanExecuteChangedFor(nameof(MoveDownCommand))]
    [NotifyCanExecuteChangedFor(nameof(RotateLeftCommand))]
    [NotifyCanExecuteChangedFor(nameof(RotateRightCommand))]
    [NotifyCanExecuteChangedFor(nameof(SavePdfCommand))]
    private bool _isBusy;

    [ObservableProperty]
    private string _busyMessage = string.Empty;

    [ObservableProperty]
    private double _progressValue;

    [ObservableProperty]
    private bool _openAfterSave = true;

    [ObservableProperty]
    private ImagePageSizeMode _imagePageSizeMode = ImagePageSizeMode.Original;

    [ObservableProperty]
    private OutputQualityMode _outputQualityMode = OutputQualityMode.Original;

    public IReadOnlyList<ImagePageSizeOption> ImagePageSizeOptions { get; } =
    [
        new(ImagePageSizeMode.Original, "Original"),
        new(ImagePageSizeMode.Letter, "US Letter"),
        new(ImagePageSizeMode.A4, "A4")
    ];

    public IReadOnlyList<OutputQualityOption> OutputQualityOptions { get; } =
    [
        new(OutputQualityMode.Original, "Original (Lossless)"),
        new(OutputQualityMode.High, "High (200 DPI)"),
        new(OutputQualityMode.Medium, "Medium (150 DPI)"),
        new(OutputQualityMode.Compact, "Compact (100 DPI)")
    ];

    partial void OnImagePageSizeModeChanged(ImagePageSizeMode value)
    {
        foreach (PageItemViewModel page in Pages)
        {
            page.ImagePageSizeMode = value;
        }
    }

    public bool IsNotBusy => !IsBusy;
    public int SourceFileCount => Pages.Select(p => p.SourceDocumentId).Distinct().Count();
    public int TotalPageCount => Pages.Count;
    public int SelectedPageCount => Pages.Count(p => p.IsIncluded);
    public int HighlightedPageCount => Pages.Count(p => p.IsHighlighted);
    public bool IsEmpty => Pages.Count == 0;

    [RelayCommand(CanExecute = nameof(CanModifyWorkspace))]
    private async Task AddFilesAsync()
    {
        IReadOnlyList<string>? files = _dialogService.ShowOpenFilesDialog(OpenFileFilter);
        if (files is null || files.Count == 0)
        {
            return;
        }

        await ImportFilesInternalAsync(files);
    }

    public async Task ImportDroppedFilesAsync(IEnumerable<string> filePaths)
    {
        if (IsBusy)
        {
            return;
        }

        List<string> expanded = [];
        foreach (string path in filePaths)
        {
            if (Directory.Exists(path))
            {
                expanded.AddRange(Directory.EnumerateFiles(path).Where(_importService.IsSupportedFile));
            }
            else
            {
                expanded.Add(path);
            }
        }

        if (expanded.Count > 0)
        {
            await ImportFilesInternalAsync(expanded);
        }
    }

    private async Task ImportFilesInternalAsync(IEnumerable<string> filePaths)
    {
        IsBusy = true;
        BusyMessage = "Importing files...";
        ProgressValue = 0;

        try
        {
            ImportResult result = await _importService.ImportFilesAsync(filePaths);

            var addedViewModels = new List<PageItemViewModel>(result.Pages.Count);
            _isBulkUpdating = true;
            try
            {
                foreach (PageItem page in result.Pages)
                {
                    var vm = new PageItemViewModel(page)
                    {
                        ImagePageSizeMode = ImagePageSizeMode
                    };
                    Pages.Add(vm);
                    addedViewModels.Add(vm);
                }
            }
            finally
            {
                _isBulkUpdating = false;
            }

            RecalculateOutputPositions();
            NotifyWorkspaceStateChanged();

            if (result.HasErrors)
            {
                string errorSummary = string.Join(
                    Environment.NewLine,
                    result.Errors.Select(e => $"• {e.FileName}: {e.Message}"));

                _dialogService.ShowWarning(
                    "Some Files Could Not Be Imported",
                    errorSummary);
            }

            if (addedViewModels.Count > 0)
            {
                _ = LoadThumbnailsAsync(addedViewModels, _thumbnailCts.Token);
            }
        }
        catch (Exception ex)
        {
            _dialogService.ShowError("Import Failed", ex.Message);
        }
        finally
        {
            IsBusy = false;
            BusyMessage = string.Empty;
            ProgressValue = 0;
        }
    }

    private async Task LoadThumbnailsAsync(
        IReadOnlyList<PageItemViewModel> items,
        CancellationToken cancellationToken)
    {
        IEnumerable<Task> tasks = items.Select(async item =>
        {
            try
            {
                await _thumbnailConcurrency.WaitAsync(cancellationToken);
                try
                {
                    if (_disposed || cancellationToken.IsCancellationRequested || !Pages.Contains(item))
                    {
                        return;
                    }

                    var bitmap = await _thumbnailService.RenderThumbnailAsync(
                        item.Model,
                        maxWidth: 160,
                        maxHeight: 200,
                        cancellationToken: cancellationToken);

                    if (!_disposed && !cancellationToken.IsCancellationRequested && Pages.Contains(item))
                    {
                        item.Thumbnail = bitmap;
                    }
                }
                finally
                {
                    if (!_disposed)
                    {
                        try
                        {
                            _thumbnailConcurrency.Release();
                        }
                        catch (ObjectDisposedException)
                        {
                            // ViewModel was disposed while thumbnail task was completing.
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Workspace was cleared, item was removed, or app is closing.
            }
            catch (ObjectDisposedException)
            {
                // ViewModel was disposed while waiting for thumbnail slot.
            }
            catch
            {
                // Leave Thumbnail null if rendering fails for a specific page.
            }
            finally
            {
                item.IsThumbnailLoading = false;
            }
        });

        await Task.WhenAll(tasks);
    }

    private bool CanModifyWorkspace() => !IsBusy;

    private bool CanSelectAll() => !IsBusy && Pages.Count > 0 && Pages.Any(p => !p.IsIncluded);

    [RelayCommand(CanExecute = nameof(CanSelectAll))]
    private void SelectAll()
    {
        foreach (PageItemViewModel page in Pages)
        {
            page.IsIncluded = true;
        }
        RecalculateOutputPositions();
        NotifyWorkspaceStateChanged();
    }

    private bool CanDeselectAll() => !IsBusy && Pages.Count > 0 && Pages.Any(p => p.IsIncluded);

    [RelayCommand(CanExecute = nameof(CanDeselectAll))]
    private void DeselectAll()
    {
        foreach (PageItemViewModel page in Pages)
        {
            page.IsIncluded = false;
        }
        RecalculateOutputPositions();
        NotifyWorkspaceStateChanged();
    }

    private bool HasHighlightedPages() => !IsBusy && Pages.Any(p => p.IsHighlighted);

    [RelayCommand(CanExecute = nameof(HasHighlightedPages))]
    private void RemoveHighlighted()
    {
        List<PageItemViewModel> toRemove = Pages.Where(p => p.IsHighlighted).ToList();
        foreach (PageItemViewModel item in toRemove)
        {
            Pages.Remove(item);
        }

        RecalculateOutputPositions();
        NotifyWorkspaceStateChanged();
    }

    private bool CanClearWorkspace() => !IsBusy && Pages.Count > 0;

    [RelayCommand(CanExecute = nameof(CanClearWorkspace))]
    private void ClearWorkspace()
    {
        if (!_dialogService.Confirm(
                "Clear Workspace",
                $"Remove all {Pages.Count} page(s) from the workspace? Your original files on disk will not be modified."))
        {
            return;
        }

        _thumbnailCts.Cancel();
        _thumbnailCts.Dispose();
        _thumbnailCts = new CancellationTokenSource();

        Pages.Clear();
        NotifyWorkspaceStateChanged();
    }

    private bool CanMoveUp()
    {
        if (IsBusy || Pages.Count < 2)
        {
            return false;
        }

        for (int i = 1; i < Pages.Count; i++)
        {
            if (Pages[i].IsHighlighted && !Pages[i - 1].IsHighlighted)
            {
                return true;
            }
        }

        return false;
    }

    [RelayCommand(CanExecute = nameof(CanMoveUp))]
    private void MoveUp()
    {
        for (int i = 1; i < Pages.Count; i++)
        {
            if (Pages[i].IsHighlighted && !Pages[i - 1].IsHighlighted)
            {
                Pages.Move(i, i - 1);
            }
        }

        RecalculateOutputPositions();
        NotifyWorkspaceStateChanged();
    }

    private bool CanMoveDown()
    {
        if (IsBusy || Pages.Count < 2)
        {
            return false;
        }

        for (int i = Pages.Count - 2; i >= 0; i--)
        {
            if (Pages[i].IsHighlighted && !Pages[i + 1].IsHighlighted)
            {
                return true;
            }
        }

        return false;
    }

    [RelayCommand(CanExecute = nameof(CanMoveDown))]
    private void MoveDown()
    {
        for (int i = Pages.Count - 2; i >= 0; i--)
        {
            if (Pages[i].IsHighlighted && !Pages[i + 1].IsHighlighted)
            {
                Pages.Move(i, i + 1);
            }
        }

        RecalculateOutputPositions();
        NotifyWorkspaceStateChanged();
    }

    public void MovePage(int oldIndex, int newIndex)
    {
        if (IsBusy ||
            oldIndex < 0 || oldIndex >= Pages.Count ||
            newIndex < 0 || newIndex >= Pages.Count ||
            oldIndex == newIndex)
        {
            return;
        }

        Pages.Move(oldIndex, newIndex);
        RecalculateOutputPositions();
        NotifyWorkspaceStateChanged();
    }

    [RelayCommand(CanExecute = nameof(HasHighlightedPages))]
    private void RotateLeft()
    {
        foreach (PageItemViewModel page in Pages.Where(p => p.IsHighlighted))
        {
            page.RotateCounterClockwise();
        }
    }

    [RelayCommand(CanExecute = nameof(HasHighlightedPages))]
    private void RotateRight()
    {
        foreach (PageItemViewModel page in Pages.Where(p => p.IsHighlighted))
        {
            page.RotateClockwise();
        }
    }

    private bool CanSavePdf() => !IsBusy && Pages.Any(p => p.IsIncluded);

    [RelayCommand(CanExecute = nameof(CanSavePdf))]
    private async Task SavePdfAsync()
    {
        List<PageItem> includedPages = Pages
            .Where(p => p.IsIncluded)
            .Select(p => p.Model)
            .ToList();

        if (includedPages.Count == 0)
        {
            return;
        }

        List<string> protectedSourcePaths = Pages
            .Select(p => p.SourceFilePath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        string defaultName = SuggestOutputFileName();
        string? outputPath = _dialogService.ShowSavePdfDialog(defaultName);
        if (string.IsNullOrWhiteSpace(outputPath))
        {
            return;
        }

        IsBusy = true;
        BusyMessage = $"Generating PDF ({includedPages.Count} page(s))...";
        ProgressValue = 0;

        try
        {
            var progress = new Progress<double>(value => ProgressValue = value * 100.0);
            PdfExportResult result = await _exportService.ExportAsync(
                includedPages,
                outputPath,
                progress,
                protectedSourcePaths: protectedSourcePaths,
                imagePageSizeMode: ImagePageSizeMode,
                outputQualityMode: OutputQualityMode);

            if (OpenAfterSave)
            {
                try
                {
                    _dialogService.OpenFileWithDefaultApp(result.OutputPath);
                }
                catch (Exception ex)
                {
                    _dialogService.ShowWarning(
                        "PDF Saved",
                        $"PDF was saved to '{result.OutputPath}', but could not be opened automatically: {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            _dialogService.ShowError("Export Failed", ex.Message);
        }
        finally
        {
            IsBusy = false;
            BusyMessage = string.Empty;
            ProgressValue = 0;
        }
    }

    private string SuggestOutputFileName()
    {
        string? firstFileName = Pages
            .Where(p => p.IsIncluded)
            .Select(p => Path.GetFileNameWithoutExtension(p.SourceFileName))
            .FirstOrDefault();

        return string.IsNullOrWhiteSpace(firstFileName)
            ? "Combined.pdf"
            : $"{firstFileName}_Combined.pdf";
    }

    private void OnPagesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
        {
            foreach (PageItemViewModel item in e.OldItems)
            {
                item.PropertyChanged -= OnPageItemPropertyChanged;
            }
        }

        if (e.NewItems is not null)
        {
            foreach (PageItemViewModel item in e.NewItems)
            {
                item.PropertyChanged += OnPageItemPropertyChanged;
            }
        }

        if (!_isBulkUpdating)
        {
            RecalculateOutputPositions();
            NotifyWorkspaceStateChanged();
        }
    }

    private void OnPageItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PageItemViewModel.IsIncluded))
        {
            RecalculateOutputPositions();
            NotifyWorkspaceStateChanged();
        }
        else if (e.PropertyName is nameof(PageItemViewModel.IsHighlighted))
        {
            NotifySelectionCommandsChanged();
        }
    }

    private void RecalculateOutputPositions()
    {
        int position = 1;
        foreach (PageItemViewModel page in Pages)
        {
            page.OutputPosition = page.IsIncluded ? position++ : null;
        }
    }

    private void NotifyWorkspaceStateChanged()
    {
        OnPropertyChanged(nameof(SourceFileCount));
        OnPropertyChanged(nameof(TotalPageCount));
        OnPropertyChanged(nameof(SelectedPageCount));
        OnPropertyChanged(nameof(HighlightedPageCount));
        OnPropertyChanged(nameof(IsEmpty));

        SelectAllCommand.NotifyCanExecuteChanged();
        DeselectAllCommand.NotifyCanExecuteChanged();
        ClearWorkspaceCommand.NotifyCanExecuteChanged();
        SavePdfCommand.NotifyCanExecuteChanged();
        NotifySelectionCommandsChanged();
    }

    private void NotifySelectionCommandsChanged()
    {
        OnPropertyChanged(nameof(HighlightedPageCount));
        RemoveHighlightedCommand.NotifyCanExecuteChanged();
        MoveUpCommand.NotifyCanExecuteChanged();
        MoveDownCommand.NotifyCanExecuteChanged();
        RotateLeftCommand.NotifyCanExecuteChanged();
        RotateRightCommand.NotifyCanExecuteChanged();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Pages.CollectionChanged -= OnPagesCollectionChanged;
        _thumbnailCts.Cancel();
        _thumbnailCts.Dispose();
    }
}

public sealed record ImagePageSizeOption(ImagePageSizeMode Mode, string Label);

public sealed record OutputQualityOption(OutputQualityMode Mode, string Label);
