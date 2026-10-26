namespace Smaoin.Shared.Seo.JsonLd;

/// <summary>
/// schema.org JSON-LD for people and what they write - <c>Person</c>, <c>Book</c>, <c>BlogPosting</c> - for a site that
/// is an author and her books rather than an organisation and its founder (<see cref="ISeoJsonLd"/>'s brand builders).
/// The data comes as arguments, not from <c>Seo:Organization</c>. A page URL may be site-relative (resolved against
/// <c>Seo:SiteBaseUrl</c>, so it agrees with the canonical) and an image relative to <c>Seo:CdnBaseUrl</c> (or the
/// site, when there is no CDN); absolute values are kept. Optional values are left out, never written as null. Each
/// method returns a serialised <c>&lt;script type="application/ld+json"&gt;</c> body, escaped so no value can close it.
/// The three shapes mirror the hand-written JSON-LD they replaced.
/// </summary>
public interface ISeoWorksJsonLd
{
    string Person(JsonLdPerson person);

    string Book(JsonLdBook book);

    string BlogPosting(JsonLdBlogPosting post);
}

/// <summary>A person: an author, a subject, a byline.</summary>
public sealed record JsonLdPerson(string Name)
{
    public string? JobTitle { get; init; }

    /// <summary>Their page: absolute, or a path on this site (<c>/about</c>).</summary>
    public string? Url { get; init; }

    /// <summary>Absolute, or a path on the CDN (<c>/assets/images/jane.webp</c>).</summary>
    public string? ImageUrl { get; init; }

    public string? Description { get; init; }

    /// <summary>Their profiles elsewhere - the same person on Instagram, Goodreads, Wikipedia.</summary>
    public IReadOnlyList<string> SameAs { get; init; } = [];
}

/// <summary>A book, with its authors.</summary>
public sealed record JsonLdBook(string Name, IReadOnlyList<JsonLdPerson> Authors)
{
    /// <summary>Its page: absolute, or a path on this site.</summary>
    public string? Url { get; init; }

    /// <summary>The cover: absolute, or a path on the CDN.</summary>
    public string? ImageUrl { get; init; }

    /// <summary>A BCP 47 language code, <c>en</c>.</summary>
    public string? InLanguage { get; init; }

    public string? Isbn { get; init; }

    public DateOnly? DatePublished { get; init; }

    /// <summary>The publisher's name, written as an <c>Organization</c>.</summary>
    public string? Publisher { get; init; }

    public string? Description { get; init; }
}

/// <summary>A blog post.</summary>
public sealed record JsonLdBlogPosting(string Headline, string Url, DateOnly DatePublished)
{
    public DateOnly? DateModified { get; init; }

    public string? Description { get; init; }

    /// <summary>Absolute, or a path on the CDN.</summary>
    public string? ImageUrl { get; init; }

    public JsonLdPerson? Author { get; init; }
}
