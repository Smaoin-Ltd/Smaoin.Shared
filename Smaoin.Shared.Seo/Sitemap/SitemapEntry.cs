namespace Smaoin.Shared.Seo.Sitemap;

/// <summary>One <c>url</c> in a sitemap. Only <see cref="Url"/> is required; the rest are written only when set.</summary>
public sealed class SitemapEntry
{
    /// <summary>The absolute URL, as the page's canonical gives it.</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary><c>lastmod</c>, as a date. Leave unset rather than give every page the build date.</summary>
    public DateTime? LastModified { get; set; }

    /// <summary>
    /// <c>changefreq</c> ("daily", "weekly", "monthly", ...). Optional; left out when not set. It defaulted to
    /// "weekly" before 2026-10, written on every entry whether or not the site meant it.
    /// </summary>
    public string? ChangeFrequency { get; set; }

    /// <summary>
    /// <c>priority</c>, 0.0 to 1.0, written to one decimal place. Optional; left out when not set. It defaulted to 0.5
    /// before 2026-10, written on every entry whether or not the site meant it.
    /// </summary>
    public double? Priority { get; set; }
}
