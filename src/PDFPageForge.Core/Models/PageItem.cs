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

    public string FormattedDimensions
    {
        get
        {
            double widthInches = EffectiveWidthPoints / 72.0;
            double heightInches = EffectiveHeightPoints / 72.0;
            return $"{widthInches:F1} × {heightInches:F1} in ({EffectiveWidthPoints:F0} × {EffectiveHeightPoints:F0} pt)";
        }
    }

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
