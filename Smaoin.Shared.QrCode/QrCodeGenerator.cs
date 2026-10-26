using QRCoder;
using System.Xml.Linq;

namespace Smaoin.Shared.QrCode;

public sealed class QrCodeGenerator : IQrCodeGenerator
{
    public string GenerateSvg(QrCodeGenerationOptions options)
    {
        if (options is null || string.IsNullOrWhiteSpace(options.Url))
            throw new ArgumentException("QR code URL is required.", nameof(options));

        var background = string.IsNullOrWhiteSpace(options.BackgroundColor) ? "#ffffff" : options.BackgroundColor;
        var eyeBorder  = string.IsNullOrWhiteSpace(options.EyeBorderColor)  ? "#c14600" : options.EyeBorderColor;

        var qrGenerator = new QRCodeGenerator();
        var qrCodeData  = qrGenerator.CreateQrCode(options.Url, QRCodeGenerator.ECCLevel.Q);
        var svgQrCode   = new SvgQRCode(qrCodeData);
        var svg         = svgQrCode.GetGraphic(10, "#000000", background, true);

        var doc = XDocument.Parse(svg);

        var bg = doc.Descendants().FirstOrDefault(e =>
            e.Name.LocalName == "rect" &&
            e.Attribute("x")?.Value == "0" &&
            e.Attribute("y")?.Value == "0")
            ?? throw new InvalidOperationException("Could not find background rectangle in SVG.");

        int width  = int.Parse(bg.Attribute("width")?.Value  ?? throw new InvalidOperationException("Background width missing."));
        int height = int.Parse(bg.Attribute("height")?.Value ?? throw new InvalidOperationException("Background height missing."));

        const int offset        = 40;
        const int eyeSize       = 70;
        const int verticalHeight = 50;
        const int eyeBorderSize = 10;

        int topLeftX    = offset;
        int topLeftY    = offset;
        int topRightX   = width  - offset - eyeSize;
        int topRightY   = offset;
        int bottomLeftX = offset;
        int bottomLeftY = height - offset - eyeSize;

        var rects = doc.Descendants()
            .Where(e => e.Name.LocalName == "rect" && e.Attribute("fill")?.Value == "#000000");

        foreach (var rect in rects)
        {
            int x = int.Parse(rect.Attribute("x")?.Value     ?? throw new InvalidOperationException("rect x missing."));
            int y = int.Parse(rect.Attribute("y")?.Value     ?? throw new InvalidOperationException("rect y missing."));
            int w = int.Parse(rect.Attribute("width")?.Value  ?? throw new InvalidOperationException("rect width missing."));
            int h = int.Parse(rect.Attribute("height")?.Value ?? throw new InvalidOperationException("rect height missing."));

            // Horizontal bars (top and bottom of each eye)
            if (((x == topLeftX    && (y == topLeftY    || y == topLeftY    + verticalHeight + eyeBorderSize)) ||
                 (x == topRightX   && (y == topRightY   || y == topRightY   + verticalHeight + eyeBorderSize)) ||
                 (x == bottomLeftX && (y == bottomLeftY || y == bottomLeftY + verticalHeight + eyeBorderSize)))
                && w == eyeSize && h == 10)
            {
                rect.SetAttributeValue("fill", eyeBorder);
            }

            // Vertical bars (left and right sides of each eye)
            if (((y == topLeftY    + 10 && (x == topLeftX    || x == topLeftX    + eyeSize - eyeBorderSize)) ||
                 (y == topRightY   + 10 && (x == topRightX   || x == topRightX   + eyeSize - eyeBorderSize)) ||
                 (y == bottomLeftY + 10 && (x == bottomLeftX || x == bottomLeftX + eyeSize - eyeBorderSize)))
                && w == 10 && h == verticalHeight)
            {
                rect.SetAttributeValue("fill", eyeBorder);
            }
        }

        return doc.ToString();
    }
}
