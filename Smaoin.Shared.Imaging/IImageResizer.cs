namespace Smaoin.Shared.Imaging;

/// <summary>
/// Resizes and re-encodes uploaded images into web-optimised JPEG and WebP variants, fixing
/// mobile-camera rotation and stripping EXIF metadata in the process.
/// </summary>
public interface IImageResizer
{
    /// <summary>
    /// Produces the standard full-size JPEG + WebP variants (and, when enabled, a centre-cropped
    /// square thumbnail in both formats), downscaling to <see cref="ImageResizerOptions.MaxWidth"/>
    /// without upscaling.
    /// </summary>
    Task<ImageVariants> ResizeAsync(Stream input, ImageResizerOptions? options = null, CancellationToken ct = default);

    /// <summary>
    /// Decodes the source once (auto-orient + EXIF strip) and re-encodes it to each requested width
    /// in both WebP and JPEG. Every requested width is returned as a key in both maps; a width larger
    /// than the source is clamped to the source width so the image is never upscaled.
    /// </summary>
    /// <param name="input">The source image stream.</param>
    /// <param name="widths">
    /// The target widths in pixels. Must be non-empty and all positive; duplicate widths are ignored.
    /// </param>
    /// <param name="options">Per-call overrides for encoder quality; falls back to the registered defaults when <see langword="null"/>.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>An <see cref="ImageWidthSet"/> whose streams the caller owns and must dispose.</returns>
    Task<ImageWidthSet> ResizeToWidthsAsync(Stream input, IReadOnlyCollection<int> widths, ImageResizerOptions? options = null, CancellationToken ct = default);
}
