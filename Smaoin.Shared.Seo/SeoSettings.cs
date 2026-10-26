using System.ComponentModel.DataAnnotations;

namespace Smaoin.Shared.Seo;

public sealed class SeoSettings
{
    public const string SectionName = "Seo";

    [Required] public string SiteBaseUrl { get; set; } = string.Empty;
    [Required] public string SiteName { get; set; } = string.Empty;
    public string? DefaultOgImageUrl { get; set; }
    public string? TwitterHandle { get; set; }

    /// <summary>
    /// Absolute base URL for static assets (logos, article images). Falls back to
    /// <see cref="SiteBaseUrl"/> when unset. Trailing slashes are trimmed.
    /// </summary>
    public string? CdnBaseUrl { get; set; }

    /// <summary>
    /// Query-string keys that, when present with a non-blank value on the current request, cause
    /// <see cref="ISeoMetaBuilder.Build"/> to mark the page <c>noindex</c> — filter / pagination
    /// parameters (e.g. <c>type</c>, <c>category</c>, <c>page</c>) that produce near-duplicate URLs
    /// search engines should not index. Matched case-insensitively. <b>Empty or null = off</b>, so a
    /// site that does not configure it keeps every page indexable (no behaviour change on adoption).
    /// </summary>
    public string[]? NoIndexQueryParams { get; set; }

    /// <summary>
    /// schema.org <c>applicationCategory</c> used for <c>WebApplication</c> (SoftwareApplication)
    /// JSON-LD, e.g. "SecurityApplication". Omitted from the output when null/empty.
    /// </summary>
    public string? DefaultApplicationCategory { get; set; }

    /// <summary>
    /// Brand profile powering the Organization / WebSite / Person / Service / … JSON-LD builders.
    /// When null, those builders return an empty string (nothing brand-specific to emit).
    /// </summary>
    public SeoOrganization? Organization { get; set; }
}
