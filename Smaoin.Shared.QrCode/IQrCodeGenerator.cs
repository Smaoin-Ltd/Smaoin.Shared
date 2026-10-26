namespace Smaoin.Shared.QrCode;

public interface IQrCodeGenerator
{
    /// <summary>
    /// Generates an SVG QR code for the given options.
    /// Returns the raw SVG string.
    /// </summary>
    string GenerateSvg(QrCodeGenerationOptions options);
}
