using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Smaoin.Shared.Seo;

/// <inheritdoc cref="ISeoMetaBuilder"/>
public sealed class SeoMetaBuilder : ISeoMetaBuilder
{
    // Search engines truncate meta descriptions at ~155–160 characters. Clamping at a word boundary is
    // a safety net so no page emits an over-long description that reads as truncated; pages should still
    // author a tight description, this only clips one that slips through.
    private const int MaxDescriptionLength = 160;

    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly SeoSettings _settings;
    private readonly string _baseUrl;
    private readonly string _cdnBaseUrl;
    private readonly HashSet<string> _noIndexParams;

    public SeoMetaBuilder(IOptions<SeoSettings> settings, IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
        _settings = settings.Value;
        _baseUrl = (_settings.SiteBaseUrl ?? string.Empty).TrimEnd('/');
        _cdnBaseUrl = string.IsNullOrWhiteSpace(_settings.CdnBaseUrl)
            ? _baseUrl
            : _settings.CdnBaseUrl!.TrimEnd('/');
        _noIndexParams = new HashSet<string>(
            _settings.NoIndexQueryParams ?? [], StringComparer.OrdinalIgnoreCase);
    }

    public SeoMetaData Build(string title, string description, string? relativePath = null,
        string? ogImage = null, bool noIndex = false)
    {
        var ctx = _httpContextAccessor.HttpContext;

        if (string.IsNullOrEmpty(relativePath))
            relativePath = ctx is { Request.Path.HasValue: true } ? ctx.Request.Path.Value : "/";

        if (!noIndex && _noIndexParams.Count > 0 && HasNoIndexParam(ctx))
            noIndex = true;

        return new SeoMetaData
        {
            Title = title,
            Description = ClampDescription(description),
            CanonicalUrl = _baseUrl + relativePath,
            OgImageUrl = ResolveOgImage(ogImage),
            NoIndex = noIndex
        };
    }

    private string? ResolveOgImage(string? ogImage)
    {
        var image = string.IsNullOrWhiteSpace(ogImage) ? _settings.DefaultOgImageUrl : ogImage;
        if (string.IsNullOrWhiteSpace(image))
            return null;

        return image.StartsWith("http", StringComparison.OrdinalIgnoreCase)
            ? image
            : $"{_cdnBaseUrl}/{image.TrimStart('/')}";
    }

    private bool HasNoIndexParam(HttpContext? ctx)
    {
        var query = ctx?.Request?.Query;
        if (query is null || query.Count == 0)
            return false;

        foreach (var kv in query)
            if (_noIndexParams.Contains(kv.Key) && kv.Value.Any(v => !string.IsNullOrWhiteSpace(v)))
                return true;

        return false;
    }

    private static string ClampDescription(string description)
    {
        if (string.IsNullOrEmpty(description) || description.Length <= MaxDescriptionLength)
            return description;

        var slice = description[..MaxDescriptionLength];
        var lastSpace = slice.LastIndexOf(' ');
        if (lastSpace > 0)
            slice = slice[..lastSpace];

        return slice.TrimEnd(',', ';', '—', '-', '.', ' ') + "…";
    }
}
