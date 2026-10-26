using System.Globalization;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Hosting;

namespace Smaoin.Shared.Seo;

/// <summary>
/// The SEO block of a page's &lt;head&gt; - title, description, canonical, robots, Open Graph, Twitter/X, hreflang and
/// JSON-LD - from one <see cref="SeoMetaData"/>:
/// <code>&lt;seo-head meta="@Model.Seo" site-name="Acme" twitter-site="@acme" structured-data="@blocks" /&gt;</code>
/// <para>
/// Seven sites carried their own copy of this partial (2026-10-05 survey) and they had drifted: one had lost the
/// "never index outside production" guard and the JSON-LD encoding fix below. One copy now, so a fix reaches every site.
/// </para>
/// <para>Register in <c>_ViewImports.cshtml</c>: <c>@addTagHelper *, Smaoin.Shared.Seo</c></para>
/// </summary>
[HtmlTargetElement("seo-head", TagStructure = TagStructure.WithoutEndTag)]
public sealed class SeoHeadTagHelper(IHostEnvironment environment) : TagHelper
{
    private static readonly HtmlEncoder Encoder = HtmlEncoder.Default;

    /// <summary>The page's metadata. Open Graph and Twitter fall back to the title and description on their own.</summary>
    public SeoMetaData? Meta { get; set; }

    /// <summary><c>og:site_name</c>, e.g. "Acme".</summary>
    public string? SiteName { get; set; }

    /// <summary><c>og:locale</c>. British English unless a site says otherwise.</summary>
    public string Locale { get; set; } = "en_GB";

    /// <summary><c>twitter:site</c>, the site's X handle with its @, or null for none.</summary>
    public string? TwitterSite { get; set; }

    /// <summary>The share image's size and description, when known (a fixed share card).</summary>
    public int? ImageWidth { get; set; }
    public int? ImageHeight { get; set; }
    public string? ImageAlt { get; set; }

    /// <summary>hreflang alternates: language code to URL.</summary>
    public IReadOnlyDictionary<string, string>? Alternates { get; set; }

    /// <summary>JSON-LD blocks (Organization, WebSite, FAQPage, BreadcrumbList...), each already serialised.</summary>
    public IEnumerable<string?>? StructuredData { get; set; }

    /// <summary>
    /// Written after every document <c>&lt;title&gt;</c> - <c>" - Acme"</c> - once: a title that already ends with
    /// it is left alone, and a page with no title is titled by <see cref="SiteName"/>. The share titles (Open Graph,
    /// Twitter/X) never carry it; the card already names the site. Null: no suffix.
    /// </summary>
    public string? TitleSuffix { get; set; }

    /// <summary>
    /// Leave the Open Graph and Twitter/X tags off a page that asked not to be indexed (<see cref="SeoMetaData.NoIndex"/>)
    /// - a thank-you page, an account page, a memorial its owner keeps out of search - so a shared link to it
    /// unfurls no card. Off by default. Outside production an indexable page keeps its tags, so a test copy still shows
    /// what production will.
    /// </summary>
    public bool OmitSocialOnNoIndex { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = null;   // the element itself is not rendered, only what it stands for
        var meta = Meta ?? new SeoMetaData();
        var html = new HtmlContentBuilder();
        var social = !(OmitSocialOnNoIndex && meta.NoIndex);

        html.AppendHtml($"<title>{Encode(DocumentTitle(meta.Title))}</title>\n");
        Tag(html, "meta", "name", "description", meta.Description);

        if (Has(meta.CanonicalUrl))
        {
            html.AppendHtml($"<link rel=\"canonical\" href=\"{Encode(meta.CanonicalUrl)}\" />\n");
            if (social) Tag(html, "meta", "property", "og:url", meta.CanonicalUrl);
        }

        // Never let a test or staging copy into a search index; in production only when the page asks - and then its
        // links are still followed unless it says otherwise.
        var production = environment.IsProduction();
        if (!production || meta.NoIndex)
        {
            var robots = !production || meta.NoFollow ? "noindex,nofollow" : "noindex,follow";
            Tag(html, "meta", "name", "robots", robots);
            Tag(html, "meta", "name", "googlebot", robots);
        }

        if (social) AppendSocial(html, meta);

        foreach (var (language, url) in Alternates ?? new Dictionary<string, string>())
            html.AppendHtml($"<link rel=\"alternate\" hreflang=\"{Encode(language)}\" href=\"{Encode(url)}\" />\n");

        // Written raw on purpose: rendered through Razor, the "+" in the media type came out as "&#x2B;", which strict
        // validators and non-browser scrapers (social unfurlers, AI crawlers) then failed to recognise as JSON-LD.
        // The payload is the caller's serialised JSON - System.Text.Json escapes <, > and &.
        foreach (var block in (StructuredData ?? []).Where(Has))
            html.AppendHtml($"<script type=\"application/ld+json\">{block}</script>\n");

        output.Content.SetHtmlContent(html);
    }

    private string DocumentTitle(string? title)
    {
        if (!Has(TitleSuffix)) return title ?? string.Empty;
        if (!Has(title)) return Has(SiteName) ? SiteName! : TitleSuffix!.Trim().TrimStart('-', '|', '–', '—', '·', ':').Trim();
        return title!.EndsWith(TitleSuffix!, StringComparison.Ordinal) ? title : title + TitleSuffix;
    }

    /// <summary>The Open Graph and Twitter/X card.</summary>
    private void AppendSocial(HtmlContentBuilder html, SeoMetaData meta)
    {
        Tag(html, "meta", "property", "og:type", Has(meta.OgType) ? meta.OgType : "website");
        Tag(html, "meta", "property", "og:site_name", SiteName);
        Tag(html, "meta", "property", "og:locale", Locale);
        Tag(html, "meta", "property", "og:title", meta.OgTitle);
        Tag(html, "meta", "property", "og:description", meta.OgDescription);
        if (Has(meta.OgImageUrl))
        {
            Tag(html, "meta", "property", "og:image", meta.OgImageUrl);
            if (ImageWidth is { } w)  Tag(html, "meta", "property", "og:image:width", w.ToString(CultureInfo.InvariantCulture));
            if (ImageHeight is { } h) Tag(html, "meta", "property", "og:image:height", h.ToString(CultureInfo.InvariantCulture));
            Tag(html, "meta", "property", "og:image:alt", ImageAlt);
        }

        Tag(html, "meta", "name", "twitter:card", meta.TwitterCard);
        Tag(html, "meta", "name", "twitter:title", meta.TwitterTitle);
        Tag(html, "meta", "name", "twitter:description", meta.TwitterDescription);
        if (Has(meta.OgImageUrl))
        {
            Tag(html, "meta", "name", "twitter:image", meta.OgImageUrl);
            Tag(html, "meta", "name", "twitter:image:alt", ImageAlt);
        }
        Tag(html, "meta", "name", "twitter:site", TwitterSite);
    }

    private static bool Has(string? value) => !string.IsNullOrWhiteSpace(value);

    private static string Encode(string? value) => Encoder.Encode(value ?? string.Empty);

    /// <summary>One <c>&lt;meta&gt;</c>, left out entirely when the value is blank.</summary>
    private static void Tag(HtmlContentBuilder html, string element, string keyAttribute, string key, string? value)
    {
        if (Has(value))
            html.AppendHtml($"<{element} {keyAttribute}=\"{key}\" content=\"{Encode(value)}\" />\n");
    }
}
