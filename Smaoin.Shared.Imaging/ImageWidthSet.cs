namespace Smaoin.Shared.Imaging;

/// <summary>
/// The result of <see cref="IImageResizer.ResizeToWidthsAsync"/>: the same source image re-encoded to
/// every requested width in both WebP and JPEG, keyed by the requested target width in pixels.
/// The set owns the underlying streams — dispose it (which disposes every variant stream) when done.
/// </summary>
public sealed class ImageWidthSet : IDisposable
{
    /// <summary>WebP-encoded variants keyed by the requested target width (pixels).</summary>
    public IReadOnlyDictionary<int, Stream> WebpByWidth { get; init; } = new Dictionary<int, Stream>();

    /// <summary>JPEG-encoded variants keyed by the requested target width (pixels).</summary>
    public IReadOnlyDictionary<int, Stream> JpegByWidth { get; init; } = new Dictionary<int, Stream>();

    /// <summary>Disposes every variant stream in both maps.</summary>
    public void Dispose()
    {
        foreach (var stream in WebpByWidth.Values)
            stream.Dispose();
        foreach (var stream in JpegByWidth.Values)
            stream.Dispose();
    }
}
