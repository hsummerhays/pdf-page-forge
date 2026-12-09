namespace PDFPageForge.Core.Models;

public sealed class PageItem
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid SourceDocumentId { get; init; }
    public required string SourceFilePath { get; init; }
    public required string SourceFileName { get; init; }
    public SourceDocumentType SourceType { get; init; }
    public int SourcePageNumber { get; init; }
    public double WidthPoints { get; init; }
    public double HeightPoints { get; init; }
    public double? DpiX { get; init; }
    public double? DpiY { get; init; }
    public int PixelWidth { get; init; }
    public int PixelHeight { get; init; }

    private int _rotationDegrees;
    public int RotationDegrees
    {
        get => _rotationDegrees;
        set => _rotationDegrees = NormalizeRotation(value);
    }

    public double EffectiveWidthPoints =>
        RotationDegrees is 90 or 270 ? HeightPoints : WidthPoints;

    public double EffectiveHeightPoints =>
        RotationDegrees is 90 or 270 ? WidthPoints : HeightPoints;

    public (double WidthPoints, double HeightPoints) GetTargetPageSize(ImagePageSizeMode imagePageSizeMode)
    {
        if (SourceType == SourceDocumentType.Pdf || imagePageSizeMode == ImagePageSizeMode.Original)
        {
            return (WidthPoints, HeightPoints);
        }

        (double shortSide, double longSide) = imagePageSizeMode switch
        {
            ImagePageSizeMode.Letter => (612.0, 792.0),
            ImagePageSizeMode.A4 => (595.2756, 841.8898),
            _ => (WidthPoints, HeightPoints)
        };

        bool isLandscape = WidthPoints > HeightPoints;
        return isLandscape ? (longSide, shortSide) : (shortSide, longSide);
    }

    public string GetFormattedDimensions(ImagePageSizeMode imagePageSizeMode)
    {
        (double baseWidth, double baseHeight) = GetTargetPageSize(imagePageSizeMode);
        double effectiveWidth = RotationDegrees is 90 or 270 ? baseHeight : baseWidth;
        double effectiveHeight = RotationDegrees is 90 or 270 ? baseWidth : baseHeight;

        double widthInches = effectiveWidth / 72.0;
        double heightInches = effectiveHeight / 72.0;
        return $"{widthInches:F1} × {heightInches:F1} in ({effectiveWidth:F0} × {effectiveHeight:F0} pt)";
    }

    public string FormattedDimensions => GetFormattedDimensions(ImagePageSizeMode.Original);

    public static int NormalizeRotation(int degrees)
    {
        int normalized = degrees % 360;
        if (normalized < 0)
        {
            normalized += 360;
        }
        return normalized;
    }
}
