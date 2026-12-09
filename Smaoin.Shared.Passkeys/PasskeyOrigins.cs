namespace Smaoin.Shared.Passkeys;

/// <summary>Which origins may ask for a passkey. Pure, so it is tested without a browser.</summary>
public static class PasskeyOrigins
{
    /// <summary>
    /// True when <paramref name="origin"/> is on <paramref name="allowed"/> exactly and the request is not
    /// <paramref name="crossOrigin"/> (a page inside another site's frame). A passkey is never offered across origins.
    /// </summary>
    public static bool IsAllowed(string? origin, bool crossOrigin, IReadOnlyCollection<string> allowed) =>
        !crossOrigin
        && !string.IsNullOrEmpty(origin)
        && allowed.Contains(origin, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The list a site is configured with, or <c>https://<paramref name="serverDomain"/></c> when it names none. Entries
    /// are trimmed and a trailing slash dropped, so <c>https://x.uk/</c> and <c>https://x.uk</c> are the same origin.
    /// </summary>
    public static string[] Normalise(string serverDomain, IEnumerable<string>? configured)
    {
        var cleaned = (configured ?? []).Select(o => o.Trim().TrimEnd('/')).Where(o => o.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return cleaned.Length > 0 ? cleaned : [$"https://{serverDomain.Trim()}"];
    }

    /// <summary>The reason <paramref name="origin"/> cannot be used, or null when it can: https only, bar plain-http localhost.</summary>
    public static string? Problem(string origin)
    {
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) || uri.PathAndQuery != "/")
            return $"'{origin}' is not an origin: write it as https://host with no path.";
        if (uri.Scheme == Uri.UriSchemeHttps) return null;
        if (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback) return null;
        return $"'{origin}' is not https, and only http://localhost is allowed without it.";
    }
}
