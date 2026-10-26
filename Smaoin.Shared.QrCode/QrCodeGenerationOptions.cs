namespace Smaoin.Shared.QrCode;

public sealed class QrCodeGenerationOptions
{
    public string Url { get; set; } = string.Empty;

    /// <summary>Background fill colour (hex, e.g. "#ffffff"). Defaults to white.</summary>
    public string BackgroundColor { get; set; } = "#ffffff";

    /// <summary>Finder-pattern eye border colour (hex). Defaults to Smaoin orange.</summary>
    public string EyeBorderColor { get; set; } = "#c14600";
}
