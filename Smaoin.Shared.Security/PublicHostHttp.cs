using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.DependencyInjection;

namespace Smaoin.Shared.Security;

/// <summary>
/// SEC-013's second half: the guard applied to an <see cref="HttpClient"/>, so every connection the client makes is
/// re-checked as it is made rather than only when the URL was accepted.
/// <para>
/// Two redirect policies, because the estate genuinely needs both. A scanner turns redirects OFF - any response at
/// all proves the TLS endpoint answered, and following a hop would be a second unchecked request. A fetcher that must
/// end up at the file follows a few hops and re-checks every one, which SEC-013 requires in those words.
/// </para>
/// </summary>
public static class PublicHostHttp
{
    /// <summary>How many hops a follower will take before giving up. Enough for a real redirect chain, not a loop.</summary>
    public const int MaxRedirects = 5;

    /// <summary>
    /// A handler that connects only to public addresses. <paramref name="followRedirects"/> stays false unless the
    /// caller needs the body at the end of the chain - and note the runtime follows redirects itself, so a follower
    /// relies on this handler's connect callback to check each hop rather than checking the URLs by hand.
    /// <para>
    /// No proxy and no cookie jar. Through a proxy the runtime connects to the PROXY and hands it the target, so the
    /// connect callback would judge the proxy's address and the rebinding defence would be gone without a sign - and
    /// a system or environment proxy (<c>HTTP_PROXY</c>) is picked up by default. A cookie jar on a pooled handler
    /// would carry what one stranger's site set to the next stranger's link.
    /// </para>
    /// </summary>
    public static SocketsHttpHandler Handler(IPublicHostGuard guard, bool followRedirects = false)
    {
        ArgumentNullException.ThrowIfNull(guard);
        return new SocketsHttpHandler
        {
            AllowAutoRedirect = followRedirects,
            MaxAutomaticRedirections = MaxRedirects,
            UseProxy = false,
            UseCookies = false,
            ConnectCallback = async (context, cancellationToken) =>
            {
                // Web ports only, on every hop (E-83). A redirect is a stranger's instruction too, and one to
                // https://public-host:6379/ would otherwise turn the fetcher into a port scanner or a client for a
                // service that is not a website. A caller checks the first URL with IsOrdinaryWebUrl; this holds
                // every hop after it to the same rule.
                if (context.DnsEndPoint.Port is not (80 or 443))
                    throw new IOException($"Refusing to connect to port {context.DnsEndPoint.Port}: only 80 and 443 are web ports.");
                var socket = await guard
                    .ConnectPublicAsync(context.DnsEndPoint.Host, context.DnsEndPoint.Port, cancellationToken)
                    .ConfigureAwait(false);
                return new NetworkStream(socket, ownsSocket: true);
            },
        };
    }

    /// <summary>
    /// Registers the guard. A site then asks for <see cref="IPublicHostGuard"/> wherever it fetches a supplied URL.
    /// <paramref name="mixed"/> moves only in the lenient direction: the default refuses a host that resolves to
    /// both public and private addresses, which is what <see cref="IPublicHostGuard.IsHostSafeAsync"/> already does.
    /// </summary>
    public static IServiceCollection AddSmaoinPublicHostGuard(
        this IServiceCollection services, MixedHost mixed = MixedHost.Refuse)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<IPublicHostGuard>(_ => new PublicHostGuard(resolve: null, mixed));
        return services;
    }

    /// <summary>
    /// Points a named client at the guard. Use on every client that fetches an address somebody else supplied; do not
    /// use it on a client calling an API the site chose, where the host is known and a private one may be legitimate.
    /// </summary>
    public static IHttpClientBuilder GuardAgainstPrivateAddresses(this IHttpClientBuilder builder, bool followRedirects = false)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.ConfigurePrimaryHttpMessageHandler(
            services => Handler(services.GetRequiredService<IPublicHostGuard>(), followRedirects));
    }
}
