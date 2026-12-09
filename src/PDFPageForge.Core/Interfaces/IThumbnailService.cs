using System.Windows.Media.Imaging;
using PDFPageForge.Core.Models;

namespace PDFPageForge.Core.Interfaces;

public interface IThumbnailService
{
    Task<BitmapSource?> RenderThumbnailAsync(
        PageItem page,
        int maxWidth = 180,
        int maxHeight = 220,
        CancellationToken cancellationToken = default);
}
