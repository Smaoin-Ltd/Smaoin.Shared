using System.Globalization;
using Microsoft.Extensions.Options;

namespace Smaoin.Shared.Seo.JsonLd;

/// <inheritdoc />
public sealed class SeoWorksJsonLd(IOptions<SeoSettings> settings, IJsonLdSerializer serializer) : ISeoWorksJsonLd
{
    private const string Context = "https://schema.org";

    private readonly string _siteUrl = settings.Value.SiteBaseUrl.TrimEnd('/');
    private readonly string _cdnUrl = string.IsNullOrWhiteSpace(settings.Value.CdnBaseUrl)
        ? settings.Value.SiteBaseUrl.TrimEnd('/')
        : settings.Value.CdnBaseUrl.TrimEnd('/');

    public string Person(JsonLdPerson person)
    {
        var schema = new Dictionary<string, object> { ["@context"] = Context };
        foreach (var (key, value) in PersonNode(person)) schema[key] = value;
        return serializer.Serialize(schema);
    }

    public string Book(JsonLdBook book)
    {
        var schema = new Dictionary<string, object>
        {
            ["@context"] = Context,
            ["@type"]    = "Book",
            ["name"]     = book.Name,
        };
        if (book.Authors.Count > 0) schema["author"] = book.Authors.Select(PersonNode).ToArray<object>();
        Add(schema, "url", Page(book.Url));
        Add(schema, "image", Image(book.ImageUrl));
        Add(schema, "inLanguage", book.InLanguage);
        Add(schema, "isbn", book.Isbn);
        Add(schema, "datePublished", Date(book.DatePublished));
        if (!string.IsNullOrWhiteSpace(book.Publisher))
            schema["publisher"] = new Dictionary<string, object> { ["@type"] = "Organization", ["name"] = book.Publisher };
        Add(schema, "description", book.Description);
        return serializer.Serialize(schema);
    }

    public string BlogPosting(JsonLdBlogPosting post)
    {
        var schema = new Dictionary<string, object>
        {
            ["@context"]      = Context,
            ["@type"]         = "BlogPosting",
            ["headline"]      = post.Headline,
            ["url"]           = Page(post.Url) ?? _siteUrl,
            ["datePublished"] = Date(post.DatePublished)!,
        };
        Add(schema, "dateModified", Date(post.DateModified));
        Add(schema, "description", post.Description);
        Add(schema, "image", Image(post.ImageUrl));
        if (post.Author is not null) schema["author"] = PersonNode(post.Author);
        return serializer.Serialize(schema);
    }

    /// <summary>A person as a node: nested in a book or a post it has no <c>@context</c> of its own.</summary>
    private Dictionary<string, object> PersonNode(JsonLdPerson person)
    {
        var node = new Dictionary<string, object> { ["@type"] = "Person", ["name"] = person.Name };
        Add(node, "jobTitle", person.JobTitle);
        Add(node, "url", Page(person.Url));
        Add(node, "image", Image(person.ImageUrl));
        Add(node, "description", person.Description);
        if (person.SameAs.Count > 0) node["sameAs"] = person.SameAs.ToArray();
        return node;
    }

    private static void Add(Dictionary<string, object> schema, string key, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value)) schema[key] = value;
    }

    private string? Page(string? url) => Resolve(url, _siteUrl);

    private string? Image(string? url) => Resolve(url, _cdnUrl);

    private static string? Resolve(string? url, string baseUrl)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return url;
        return baseUrl + "/" + url.TrimStart('/');
    }

    private static string? Date(DateOnly? date) => date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
