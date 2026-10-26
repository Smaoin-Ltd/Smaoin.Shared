namespace Smaoin.Shared.Imaging;

public sealed class ImageVariants : IDisposable
{
    public Stream FullJpeg { get; init; } = Stream.Null;
    public Stream FullWebp { get; init; } = Stream.Null;
    public Stream? ThumbJpeg { get; init; }
    public Stream? ThumbWebp { get; init; }

    public void Dispose()
    {
        FullJpeg.Dispose();
        FullWebp.Dispose();
        ThumbJpeg?.Dispose();
        ThumbWebp?.Dispose();
    }
}
