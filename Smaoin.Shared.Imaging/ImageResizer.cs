using Microsoft.Extensions.Options;
using SkiaSharp;

namespace Smaoin.Shared.Imaging;

/// <summary>
/// <see cref="IImageResizer"/> on SkiaSharp (MIT; Google's Skia, as in Chrome and Android). Moved from ImageSharp on
/// 2026-10-08: the only fix for ImageSharp's October 2026 advisories was its v4, which needs a paid licence key.
/// Decoding applies the camera's EXIF orientation; encoding writes pixels only, so EXIF (and GPS) never survives.
/// Transparency is flattened onto white for JPEG, which has no alpha channel.
/// </summary>
public sealed class ImageResizer : IImageResizer
{
    private static readonly SKSamplingOptions Sampling = new(SKCubicResampler.Mitchell);

    private readonly ImageResizerOptions _defaults;

    public ImageResizer(IOptions<ImageResizerOptions> options)
    {
        _defaults = options.Value;
    }

    public async Task<ImageVariants> ResizeAsync(Stream input, ImageResizerOptions? options = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var opts = options ?? _defaults;
        using var image = await DecodeUprightAsync(input, ct);

        using var full = image.Width > opts.MaxWidth ? ResizeToWidth(image, opts.MaxWidth) : image.Copy();
        var fullJpeg = Encode(full, SKEncodedImageFormat.Jpeg, opts.JpegQuality);
        var fullWebp = Encode(full, SKEncodedImageFormat.Webp, opts.WebpQuality);

        Stream? thumbJpeg = null;
        Stream? thumbWebp = null;
        if (opts.GenerateThumb)
        {
            using var thumb = SquareThumbnail(full, opts.ThumbSize);
            thumbJpeg = Encode(thumb, SKEncodedImageFormat.Jpeg, opts.ThumbJpegQuality);
            thumbWebp = Encode(thumb, SKEncodedImageFormat.Webp, opts.ThumbWebpQuality);
        }

        return new ImageVariants
        {
            FullJpeg  = fullJpeg,
            FullWebp  = fullWebp,
            ThumbJpeg = thumbJpeg,
            ThumbWebp = thumbWebp
        };
    }

    public async Task<ImageWidthSet> ResizeToWidthsAsync(
        Stream input,
        IReadOnlyCollection<int> widths,
        ImageResizerOptions? options = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(widths);
        if (widths.Count == 0)
            throw new ArgumentException("At least one target width is required.", nameof(widths));
        if (widths.Any(w => w <= 0))
            throw new ArgumentException("Target widths must be positive.", nameof(widths));

        var opts = options ?? _defaults;
        using var image = await DecodeUprightAsync(input, ct);   // decode once: upright, EXIF gone on encode

        var webp = new Dictionary<int, Stream>();
        var jpeg = new Dictionary<int, Stream>();
        var completed = false;
        try
        {
            foreach (var width in widths.Distinct())
            {
                ct.ThrowIfCancellationRequested();
                // Never upscale past the source width (ResizeMode.Max behaviour).
                using var resized = width < image.Width ? ResizeToWidth(image, width) : image.Copy();
                webp[width] = Encode(resized, SKEncodedImageFormat.Webp, opts.WebpQuality);
                jpeg[width] = Encode(resized, SKEncodedImageFormat.Jpeg, opts.JpegQuality);
            }
            completed = true;
            return new ImageWidthSet { WebpByWidth = webp, JpegByWidth = jpeg };
        }
        finally
        {
            if (!completed)
            {
                foreach (var stream in webp.Values)
                    stream.Dispose();
                foreach (var stream in jpeg.Values)
                    stream.Dispose();
            }
        }
    }

    /// <summary>Decodes the whole input and turns it the way the camera's EXIF orientation says.</summary>
    private static async Task<SKBitmap> DecodeUprightAsync(Stream input, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await input.CopyToAsync(buffer, ct);
        using var data = SKData.CreateCopy(buffer.ToArray());
        using var codec = SKCodec.Create(data) ?? throw new InvalidDataException("The file is not an image we can read.");
        var decoded = SKBitmap.Decode(codec) ?? throw new InvalidDataException("The image could not be decoded.");
        if (codec.EncodedOrigin == SKEncodedOrigin.TopLeft) return decoded;
        using (decoded)
            return Orient(decoded, codec.EncodedOrigin);
    }

    /// <summary>
    /// The eight EXIF orientations as a canvas transform onto a bitmap of the upright size. Each maps a stored pixel
    /// (x, y) of a w x h image to where it belongs; the four that turn the image through 90 degrees swap w and h.
    /// </summary>
    private static SKBitmap Orient(SKBitmap source, SKEncodedOrigin origin)
    {
        var swaps = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var upright = new SKBitmap(swaps ? source.Height : source.Width, swaps ? source.Width : source.Height, source.ColorType, source.AlphaType);
        using var canvas = new SKCanvas(upright);
        float w = source.Width, h = source.Height;
        switch (origin)
        {
            case SKEncodedOrigin.TopRight: canvas.Scale(-1, 1); canvas.Translate(-w, 0); break;                    // (w-x, y): mirrored
            case SKEncodedOrigin.BottomRight: canvas.RotateDegrees(180); canvas.Translate(-w, -h); break;          // (w-x, h-y): upside down
            case SKEncodedOrigin.BottomLeft: canvas.Scale(1, -1); canvas.Translate(0, -h); break;                  // (x, h-y): flipped
            case SKEncodedOrigin.LeftTop: canvas.RotateDegrees(90); canvas.Scale(1, -1); break;                    // (y, x): transposed
            case SKEncodedOrigin.RightTop: canvas.Translate(h, 0); canvas.RotateDegrees(90); break;                // (h-y, x): phone held upright
            case SKEncodedOrigin.RightBottom: canvas.Translate(h, w); canvas.RotateDegrees(90); canvas.Scale(-1, 1); break;   // (h-y, w-x): transverse
            case SKEncodedOrigin.LeftBottom: canvas.Translate(0, w); canvas.RotateDegrees(270); break;            // (y, w-x): turned left
            case SKEncodedOrigin.TopLeft:
            default: break;
        }
        canvas.DrawBitmap(source, 0, 0, SKSamplingOptions.Default);   // whole-pixel moves: nearest is exact
        return upright;
    }

    private static SKBitmap ResizeToWidth(SKBitmap source, int width)
    {
        var height = Math.Max(1, (int)Math.Round(source.Height * (double)width / source.Width));
        return source.Resize(new SKImageInfo(width, height, source.ColorType, source.AlphaType), Sampling)
            ?? throw new InvalidOperationException("The image could not be resized.");
    }

    /// <summary>The centre square of the image, scaled to <paramref name="size"/>.</summary>
    private static SKBitmap SquareThumbnail(SKBitmap source, int size)
    {
        var crop = Math.Min(source.Width, source.Height);
        var area = SKRect.Create((source.Width - crop) / 2f, (source.Height - crop) / 2f, crop, crop);
        var thumb = new SKBitmap(size, size, source.ColorType, source.AlphaType);
        using var canvas = new SKCanvas(thumb);
        using var image = SKImage.FromBitmap(source);
        canvas.DrawImage(image, area, SKRect.Create(size, size), Sampling);
        return thumb;
    }

    /// <summary>Encodes the pixels only - no metadata - with JPEG flattened onto white, since it has no transparency.</summary>
    private static MemoryStream Encode(SKBitmap bitmap, SKEncodedImageFormat format, int quality)
    {
        SKData? data;
        if (format == SKEncodedImageFormat.Jpeg && bitmap.AlphaType != SKAlphaType.Opaque)
        {
            using var flat = new SKBitmap(bitmap.Width, bitmap.Height, SKColorType.Rgb888x, SKAlphaType.Opaque);
            using (var canvas = new SKCanvas(flat))
            {
                canvas.Clear(SKColors.White);
                canvas.DrawBitmap(bitmap, 0, 0, SKSamplingOptions.Default);
            }
            using var flatImage = SKImage.FromBitmap(flat);
            data = flatImage.Encode(format, quality);
        }
        else
        {
            using var image = SKImage.FromBitmap(bitmap);
            data = image.Encode(format, quality);
        }
        using (data)
        {
            if (data is null) throw new InvalidOperationException($"The image could not be encoded as {format}.");
            var stream = new MemoryStream();
            data.SaveTo(stream);
            stream.Position = 0;
            return stream;
        }
    }
}
