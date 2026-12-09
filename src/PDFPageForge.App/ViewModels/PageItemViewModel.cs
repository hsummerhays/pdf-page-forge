using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using PDFPageForge.Core.Models;

namespace PDFPageForge.App.ViewModels;

public sealed partial class PageItemViewModel : ObservableObject
{
    public PageItemViewModel(PageItem model)
    {
        Model = model ?? throw new ArgumentNullException(nameof(model));
    }

    public PageItem Model { get; }

    public Guid Id => Model.Id;
    public Guid SourceDocumentId => Model.SourceDocumentId;
    public string SourceFilePath => Model.SourceFilePath;
    public string SourceFileName => Model.SourceFileName;
    public int SourcePageNumber => Model.SourcePageNumber;
    public SourceDocumentType SourceType => Model.SourceType;
    public string SourceTypeLabel => Model.SourceType == SourceDocumentType.Pdf ? "PDF" : "IMG";
    public string FormattedDimensions => Model.GetFormattedDimensions(_imagePageSizeMode);

    private ImagePageSizeMode _imagePageSizeMode = ImagePageSizeMode.Original;
    public ImagePageSizeMode ImagePageSizeMode
    {
        get => _imagePageSizeMode;
        set
        {
            if (_imagePageSizeMode != value)
            {
                _imagePageSizeMode = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(FormattedDimensions));
            }
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OutputPositionDisplay))]
    private bool _isIncluded = true;

    [ObservableProperty]
    private bool _isHighlighted;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OutputPositionDisplay))]
    private int? _outputPosition;

    [ObservableProperty]
    private BitmapSource? _thumbnail;

    [ObservableProperty]
    private bool _isThumbnailLoading = true;

    public int RotationDegrees
    {
        get => Model.RotationDegrees;
        set
        {
            int normalized = PageItem.NormalizeRotation(value);
            if (Model.RotationDegrees != normalized)
            {
                Model.RotationDegrees = normalized;
                OnPropertyChanged();
                OnPropertyChanged(nameof(FormattedDimensions));
                OnPropertyChanged(nameof(RotationDisplay));
                OnPropertyChanged(nameof(HasRotation));
            }
        }
    }

    public bool HasRotation => RotationDegrees != 0;

    public string RotationDisplay => RotationDegrees == 0 ? string.Empty : $"{RotationDegrees}°";

    public string OutputPositionDisplay =>
        IsIncluded && OutputPosition.HasValue ? $"#{OutputPosition.Value}" : "Excluded";

    public void RotateClockwise() => RotationDegrees += 90;

    public void RotateCounterClockwise() => RotationDegrees -= 90;
}
