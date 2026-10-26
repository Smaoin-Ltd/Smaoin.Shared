namespace Smaoin.Shared.Seo;

/// <summary>
/// Builds per-page <see cref="SeoMetaData"/> (title, description, canonical URL, Open Graph image and
/// robots control) from a page's title/description and the current request. Canonicals are anchored to
/// the configured <c>Seo:SiteBaseUrl</c> rather than the request host, so they stay stable behind a
/// proxy/CDN; Open Graph images are resolved against <c>Seo:CdnBaseUrl</c> and the shared
/// <c>Seo:DefaultOgImageUrl</c> fallback. This is the meta half of the SEO surface — the JSON-LD half is
/// <see cref="Smaoin.Shared.Seo.JsonLd.ISeoJsonLd"/>.
/// </summary>
public interface ISeoMetaBuilder
{
    /// <summary>
    /// Builds the metadata for a page.
    /// </summary>
    /// <param name="title">The page title (used verbatim, and as the OG/Twitter title fallback).</param>
    /// <param name="description">
    /// The meta description. Clamped at a word boundary to ~160 characters (search-result width) so an
    /// over-long value never reads as truncated; well-authored descriptions are returned unchanged.
    /// </param>
    /// <param name="relativePath">
    /// The path portion of the canonical URL (e.g. <c>/services/roofing</c>). When null or empty it is
    /// taken from the current request path, defaulting to <c>/</c> when there is no request context.
    /// </param>
    /// <param name="ogImage">
    /// The Open Graph image. Absolute (<c>http…</c>) values are used as-is; a relative value is resolved
    /// against <c>Seo:CdnBaseUrl</c>. When null/blank, <c>Seo:DefaultOgImageUrl</c> is used (also resolved
    /// against the CDN base); when that is unset too, no image is emitted.
    /// </param>
    /// <param name="noIndex">
    /// Forces <c>noindex</c> when true. When false, the page is still marked <c>noindex</c> if the request
    /// carries any of the configured <see cref="SeoSettings.NoIndexQueryParams"/>.
    /// </param>
    SeoMetaData Build(
        string title,
        string description,
        string? relativePath = null,
        string? ogImage = null,
        bool noIndex = false);
}
