using System.ComponentModel.DataAnnotations;

namespace Smaoin.Shared.Imaging;

public sealed class ImageResizerOptions
{
    public const string SectionName = "ImageResizer";

    [Range(100, 10000)] public int MaxWidth         { get; set; } = 1200;
    [Range(1,   100)]   public int JpegQuality      { get; set; } = 85;
    [Range(1,   100)]   public int WebpQuality      { get; set; } = 75;
    public bool GenerateThumb { get; set; } = false;
    [Range(50,  2000)]  public int ThumbSize        { get; set; } = 400;
    [Range(1,   100)]   public int ThumbJpegQuality { get; set; } = 80;
    [Range(1,   100)]   public int ThumbWebpQuality { get; set; } = 78;

    /// <summary>
    /// Optional config-driven default target widths (pixels) for a multi-width fan-out. Bind these from
    /// configuration and pass them to <see cref="IImageResizer.ResizeToWidthsAsync"/>; the per-call
    /// <c>widths</c> argument remains the primary API. <see langword="null"/> by default, so existing
    /// callers are unaffected.
    /// </summary>
    public int[]? Widths { get; set; }
}
