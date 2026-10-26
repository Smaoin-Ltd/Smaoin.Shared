using System.Net;
using System.Net.Sockets;

namespace Smaoin.Shared.Security;

/// <summary>
/// SEC-013. Whether an address is somewhere on the public internet, for any site that fetches a URL somebody else
/// supplied - a scan target, a link in a forwarded email, a URL typed into a form. Such a request is a stranger's
/// instruction to the server, so it must never reach this machine, the container network, the host's neighbours or a
/// cloud metadata service.
/// <para>
/// One authoritative implementation, rather than each site keeping its own list and quietly disagreeing over the
/// edges (for example whether the 198.18.0.0/15 benchmarking range is treated as private).
/// </para>
/// </summary>
public static class PublicAddress
{
    /// <summary>This machine, a private network, or otherwise not somewhere on the public internet.</summary>
    public static bool IsPrivate(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();

        if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any))
            return true;

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
            return address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast
                || address.GetAddressBytes()[0] is >= 0xfc and <= 0xfd;    // fc00::/7 unique local

        if (address.AddressFamily != AddressFamily.InterNetwork)
            return true;   // an address family we do not understand is not one we will connect to

        var b = address.GetAddressBytes();
        return b[0] switch
        {
            0 or 10 or 127 => true,                            // this network, private, loopback
            100 => b[1] is >= 64 and <= 127,                    // carrier-grade NAT
            169 => b[1] == 254,                                 // link-local, and the cloud metadata service
            172 => b[1] is >= 16 and <= 31,                     // private
            192 => b[1] == 168 || (b[1] == 0 && b[2] == 0),     // private, and IETF protocol assignments
            198 => b[1] is 18 or 19,                            // benchmarking
            >= 224 => true,                                      // multicast and reserved
            _ => false,
        };
    }

    /// <summary>An ordinary web address, before anything is looked up: http or https, on a port a website answers on.</summary>
    public static bool IsOrdinaryWebUrl(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);
        if (!url.IsAbsoluteUri || (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps)) return false;
        return url.IsDefaultPort || url.Port is 80 or 443;
    }
}

/// <summary>How a host's addresses are looked up. Injectable so the rebinding case can be tested without DNS.</summary>
public delegate Task<IPAddress[]> ResolveHost(string host, CancellationToken cancellationToken);

/// <summary>What to do about a host that resolves to public AND private addresses.</summary>
public enum MixedHost
{
    /// <summary>
    /// Refuse it. A name answering with both is misconfigured or hostile, and connecting to the public one gives
    /// whoever controls it another go. This also keeps <see cref="IPublicHostGuard.ConnectPublicAsync"/> as strict
    /// as <see cref="IPublicHostGuard.IsHostSafeAsync"/>, which already refuses such a host - a guard whose
    /// connect-time check is weaker than its up-front one has it exactly the wrong way round, since connect time is
    /// the one that defeats rebinding.
    /// </summary>
    Refuse,

    /// <summary>
    /// Connect to the public addresses and ignore the private ones. Only for a caller that must reach a host whose
    /// DNS legitimately carries an internal address too, such as split-horizon DNS.
    /// </summary>
    UseThePublicAddresses,
}

/// <summary>
/// Answers "may I make a request to this host" and opens connections only to public addresses. Both are needed: the
/// up-front check is the useful error message, and the connect-time check is the one that defeats DNS rebinding,
/// where a name resolves public for the check and private for the connection.
/// </summary>
public interface IPublicHostGuard
{
    /// <summary>True only if the host resolves to at least one address and every one of them is public.</summary>
    Task<bool> IsHostSafeAsync(string host, CancellationToken cancellationToken = default);

    /// <summary>A connected socket to a public address of the host, or <see cref="IOException"/> if there is none.</summary>
    Task<Socket> ConnectPublicAsync(string host, int port, CancellationToken cancellationToken = default);
}

/// <inheritdoc cref="IPublicHostGuard"/>
public sealed class PublicHostGuard(ResolveHost? resolve = null, MixedHost mixed = MixedHost.Refuse) : IPublicHostGuard
{
    /// <summary>How long one address gets before the next is tried. A dead address must not hold up the request.</summary>
    public static readonly TimeSpan PerAddressTimeout = TimeSpan.FromSeconds(8);

    private readonly ResolveHost _resolve = resolve ?? (static (host, ct) => Dns.GetHostAddressesAsync(host, ct));

    public async Task<bool> IsHostSafeAsync(string host, CancellationToken cancellationToken = default)
    {
        if (IPAddress.TryParse(host, out var literal)) return !PublicAddress.IsPrivate(literal);

        IPAddress[] addresses;
        try { addresses = await _resolve(host, cancellationToken).ConfigureAwait(false); }
        catch (Exception ex) when (ex is SocketException or ArgumentException) { return false; }

        return addresses.Length > 0 && Array.TrueForAll(addresses, a => !PublicAddress.IsPrivate(a));
    }

    public async Task<Socket> ConnectPublicAsync(string host, int port, CancellationToken cancellationToken = default)
    {
        var addresses = await _resolve(host, cancellationToken).ConfigureAwait(false);

        // IPv4 first: a host with no working outbound IPv6 would otherwise wait on an AAAA address until the whole
        // request times out, because a custom ConnectCallback replaces the runtime's own multi-address fallback.
        if (mixed == MixedHost.Refuse && Array.Exists(addresses, PublicAddress.IsPrivate))
            throw new IOException($"Refusing to connect to '{host}': it resolves to a non-public address.");

        var candidates = addresses
            .Where(a => !PublicAddress.IsPrivate(a))
            .OrderBy(a => a.AddressFamily == AddressFamily.InterNetwork ? 0 : 1)
            .ToArray();

        if (candidates.Length == 0)
            throw new IOException($"Refusing to connect to non-public host '{host}'.");

        Exception? last = null;
        foreach (var address in candidates)
        {
            var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                using var attempt = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                attempt.CancelAfter(PerAddressTimeout);
                await socket.ConnectAsync(address, port, attempt.Token).ConfigureAwait(false);
                return socket;
            }
            catch (Exception ex) when (ex is SocketException or OperationCanceledException)
            {
                socket.Dispose();
                last = ex;
                cancellationToken.ThrowIfCancellationRequested();   // the caller gave up: stop, do not try the rest
            }
        }

        throw new IOException($"Could not connect to any public address for '{host}'.", last);
    }
}
