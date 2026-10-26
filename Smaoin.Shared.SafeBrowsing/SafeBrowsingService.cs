using Microsoft.Extensions.Options;
using System.Text;
using System.Text.Json;

namespace Smaoin.Shared.SafeBrowsing;

/// <summary>
/// Google Safe Browsing v4 <c>threatMatches:find</c> for one URL.
/// <list type="bullet">
/// <item><b>The path is <c>./threatMatches:find</c>.</b> Written without the <c>./</c>, a URI parser reads the part
/// before the colon as a scheme: the request became the absolute URI <c>threatmatches:find?key=...</c>, HttpClient
/// ignored the base address, and the real handler threw <see cref="NotSupportedException"/> on every call. Callers
/// fail open on an exception, so every URL passed (every published version, until this was tested).</item>
/// <item><b>The key travels in the <c>X-Goog-Api-Key</c> header</b>, never in the URL, where request logs and URL
/// scans would keep it - the header Google's API-key guidance prefers to the <c>key</c> parameter.</item>
/// <item><b>A client per lookup</b> from <see cref="IHttpClientFactory"/>, so a singleton still gets the factory's
/// handler rotation (DNS changes, connection lifetimes) instead of one client held for the life of the process.</item>
/// <item><b>Anything but an answer throws</b> - an error status (<see cref="HttpRequestException"/>) or a body that is
/// not JSON - and the caller decides what failing open or closed means for it.</item>
/// </list>
/// </summary>
public sealed class SafeBrowsingService : ISafeBrowsingService
{
    /// <summary>Relative to the configured base address (<see cref="SafeBrowsingOptions.BaseUrl"/>).</summary>
    internal const string FindPath = "./threatMatches:find";

    internal const string ApiKeyHeader = "X-Goog-Api-Key";

    private readonly string _apiKey;
    private readonly IHttpClientFactory _httpClientFactory;

    public SafeBrowsingService(IOptions<SafeBrowsingOptions> options, IHttpClientFactory httpClientFactory)
    {
        _apiKey            = options.Value.ApiKey;
        _httpClientFactory = httpClientFactory;
    }

    public async Task<bool> IsUrlSafeAsync(string url, CancellationToken cancellationToken = default)
    {
        var requestBody = new
        {
            client = new { clientId = "smaoin", clientVersion = "1.0" },
            threatInfo = new
            {
                threatTypes      = new[] { "MALWARE", "SOCIAL_ENGINEERING", "UNWANTED_SOFTWARE" },
                platformTypes    = new[] { "ANY_PLATFORM" },
                threatEntryTypes = new[] { "URL" },
                threatEntries    = new[] { new { url } }
            }
        };

        var client = _httpClientFactory.CreateClient(nameof(SafeBrowsingService));
        using var request = new HttpRequestMessage(HttpMethod.Post, FindPath)
        {
            Content = new StringContent(JsonSerializer.Serialize(requestBody), Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation(ApiKeyHeader, _apiKey);

        using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        var content = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return !HasMatches(content);
    }

    /// <summary>
    /// No match is an empty object ("{}", however it is laid out); a match is a non-empty <c>matches</c> array. Read as
    /// JSON rather than compared with "{}", so whitespace or an empty array cannot turn "safe" into "unsafe".
    /// </summary>
    private static bool HasMatches(string content)
    {
        if (string.IsNullOrWhiteSpace(content)) return false;

        using var document = JsonDocument.Parse(content);
        return document.RootElement.ValueKind == JsonValueKind.Object
            && document.RootElement.TryGetProperty("matches", out var matches)
            && matches.ValueKind == JsonValueKind.Array
            && matches.GetArrayLength() > 0;
    }
}
