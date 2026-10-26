using System.Globalization;
using System.Text;
using System.Xml;

namespace Smaoin.Shared.Seo.Sitemap;

/// <summary>
/// Writes the sitemaps.org <c>urlset</c>. Numbers and dates are written in the invariant culture - the protocol's
/// decimal point is a dot and its dates are Gregorian, whatever culture the server runs in. <c>lastmod</c>,
/// <c>changefreq</c> and <c>priority</c> are each written only when the entry sets them.
/// </summary>
public sealed class SitemapBuilder : ISitemapBuilder
{
    public string Build(IEnumerable<SitemapEntry> entries)
    {
        var sb = new StringBuilder();
        var settings = new XmlWriterSettings { Encoding = Encoding.UTF8, Indent = true };

        // XmlWriter takes its declared encoding from the underlying TextWriter, not from
        // XmlWriterSettings.Encoding. A plain StringBuilder is wrapped in a UTF-16 StringWriter, so the
        // declaration would (wrongly) read encoding="utf-16" while the sitemap is served as UTF-8. This
        // writer reports UTF-8 so the declaration matches the transport.
        using (var writer = XmlWriter.Create(new Utf8StringWriter(sb), settings))
        {
            writer.WriteStartDocument();
            writer.WriteStartElement("urlset", "http://www.sitemaps.org/schemas/sitemap/0.9");

            foreach (var entry in entries)
            {
                writer.WriteStartElement("url");
                writer.WriteElementString("loc", entry.Url);
                if (entry.LastModified.HasValue)
                    writer.WriteElementString("lastmod", entry.LastModified.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                if (!string.IsNullOrWhiteSpace(entry.ChangeFrequency))
                    writer.WriteElementString("changefreq", entry.ChangeFrequency);
                if (entry.Priority.HasValue)
                    writer.WriteElementString("priority", entry.Priority.Value.ToString("F1", CultureInfo.InvariantCulture));
                writer.WriteEndElement();
            }

            writer.WriteEndElement();
        }

        return sb.ToString();
    }

    private sealed class Utf8StringWriter(StringBuilder sb) : StringWriter(sb)
    {
        public override Encoding Encoding => Encoding.UTF8;
    }
}
