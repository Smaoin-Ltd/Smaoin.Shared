using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Http;

namespace Smaoin.Shared.Security;

/// <summary>
/// Resolves the real client IP for a request that arrives behind Cloudflare and a reverse proxy
/// (e.g. Caddy). Returns the first candidate header that yields an address that ACTUALLY parses as an IP,
/// then falls back to the transport connection peer.
/// <para>
/// Header values are never relayed unvalidated: an unresolved reverse-proxy placeholder (such as a
/// literal <c>{http.request.client_ip}</c>) or any spoofed non-IP string is skipped. Callers can
/// therefore use the result in logs, or for geo/tax lookups, without a bad value 4xx-ing a downstream
/// API. For a rate-limiting / abuse key use <see cref="ResolveRateLimitKey(HttpContext, IReadOnlyList{string}?)"/>,
/// which also counts an IPv6 client by its /64.
/// </para>
/// </summary>
public static class ClientIpResolver
{
    private const string ForwardedFor = "X-Forwarded-For";

    /// <summary>
    /// Default header priority: the reverse-proxy-set real IP, then Cloudflare's connecting IP, then
    /// <c>X-Forwarded-For</c> read from the right (see <see cref="Resolve(IHeaderDictionary, IPAddress?, IReadOnlyList{string}?)"/>).
    /// Only trust these when the origin is reachable solely via the proxy / Cloudflare — otherwise a
    /// client could forge them.
    /// </summary>
    public static readonly string[] DefaultHeaderPriority = ["X-Real-IP", "CF-Connecting-IP", ForwardedFor];

    /// <summary>
    /// Resolves the client IP for the current request, or <c>null</c> when none can be determined.
    /// </summary>
    public static string? Resolve(HttpContext context, IReadOnlyList<string>? headerPriority = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Resolve(context.Request.Headers, context.Connection.RemoteIpAddress, headerPriority);
    }

    /// <summary>
    /// Header/peer overload — resolves without an <see cref="HttpContext"/> so it is trivially unit-testable.
    /// <para>
    /// <c>X-Forwarded-For</c> is read from the RIGHT: the right-most hop that is not one of our own proxies (a private,
    /// loopback or link-local address - the container network, the host). Every proxy appends the address it was
    /// connected from to the right of whatever arrived, so the left of the chain is whatever the client chose to send:
    /// keyed on it, one attacker was any number of clients, and could put any address in the logs. Reading stops at
    /// a hop that does not parse - nothing to its left can be trusted either - and a chain of only private hops gives
    /// no answer, so the next header (or the peer) decides. Every other header is one address, read as before.
    /// </para>
    /// </summary>
    public static string? Resolve(IHeaderDictionary headers, IPAddress? peer, IReadOnlyList<string>? headerPriority = null) =>
        ResolveAddress(headers, peer, headerPriority)?.ToString();

    /// <summary>
    /// The key a rate limit should count the current request's client by (SEC-017), or <c>null</c> when no address
    /// can be determined: <see cref="RateLimitKey"/> of the address <see cref="Resolve(HttpContext, IReadOnlyList{string}?)"/> finds.
    /// </summary>
    public static string? ResolveRateLimitKey(HttpContext context, IReadOnlyList<string>? headerPriority = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ResolveRateLimitKey(context.Request.Headers, context.Connection.RemoteIpAddress, headerPriority);
    }

    /// <summary>Header/peer overload of <see cref="ResolveRateLimitKey(HttpContext, IReadOnlyList{string}?)"/>.</summary>
    public static string? ResolveRateLimitKey(IHeaderDictionary headers, IPAddress? peer, IReadOnlyList<string>? headerPriority = null) =>
        ResolveAddress(headers, peer, headerPriority) is { } address ? RateLimitKey(address) : null;

    /// <summary>
    /// The key a rate limit counts <paramref name="address"/> by. An IPv6 address counts by its /64 (written
    /// <c>2001:db8:1:2::/64</c>): one home or mobile connection is handed a whole /64 and may use any address in it,
    /// so keyed by the full address one client was an unlimited number of clients. IPv4 counts by the address, and an
    /// IPv4 address wrapped as IPv6 is unwrapped first. Not for logs or storage - that is
    /// <see cref="Resolve(HttpContext, IReadOnlyList{string}?)"/>.
    /// </summary>
    public static string RateLimitKey(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (address.AddressFamily != AddressFamily.InterNetworkV6) return address.ToString();

        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return $"{new IPAddress(bytes)}/64";
    }

    private static IPAddress? ResolveAddress(IHeaderDictionary headers, IPAddress? peer, IReadOnlyList<string>? headerPriority)
    {
        ArgumentNullException.ThrowIfNull(headers);

        foreach (var header in headerPriority ?? DefaultHeaderPriority)
        {
            var hops = headers[header].ToString().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var ip = string.Equals(header, ForwardedFor, StringComparison.OrdinalIgnoreCase) ? RightmostClientHop(hops) : FirstParseable(hops);
            if (ip is not null) return ip;
        }

        return peer;
    }

    private static IPAddress? FirstParseable(string[] candidates)
    {
        foreach (var candidate in candidates)
        {
            if (IPAddress.TryParse(candidate, out var ip))
                return ip;
        }
        return null;
    }

    private static IPAddress? RightmostClientHop(string[] hops)
    {
        for (var i = hops.Length - 1; i >= 0; i--)
        {
            if (!IPAddress.TryParse(hops[i], out var ip)) return null;   // nothing to the left of garbage is trusted
            if (!PublicAddress.IsPrivate(ip)) return ip;
        }
        return null;
    }
}

/// <summary>Convenience access to <see cref="ClientIpResolver"/> from an <see cref="HttpContext"/>.</summary>
public static class HttpContextClientIpExtensions
{
    /// <summary>
    /// Returns the validated real client IP (see <see cref="ClientIpResolver"/>), or <c>null</c>. For logs and storage;
    /// a rate limit keys on <see cref="GetClientRateLimitKey"/>.
    /// </summary>
    public static string? GetClientIp(this HttpContext context, IReadOnlyList<string>? headerPriority = null)
        => ClientIpResolver.Resolve(context, headerPriority);

    /// <summary>
    /// The key a rate limit should count this client by - the IPv4 address, or the /64 an IPv6 address is in (see
    /// <see cref="ClientIpResolver.RateLimitKey"/>) - or <c>null</c> when no address can be determined.
    /// </summary>
    public static string? GetClientRateLimitKey(this HttpContext context, IReadOnlyList<string>? headerPriority = null)
        => ClientIpResolver.ResolveRateLimitKey(context, headerPriority);
}
