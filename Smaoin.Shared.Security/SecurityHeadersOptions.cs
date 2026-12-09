using System.ComponentModel.DataAnnotations;

namespace Smaoin.Shared.Security;

public sealed class SecurityHeadersOptions
{
    public const string SectionName = "SecurityHeaders";

    public string? ContentSecurityPolicy { get; set; }
    public bool UseNonce { get; set; } = true;

    /// <summary>
    /// Request path prefixes the CSP is NOT applied to (case-insensitive, e.g. <c>/Admin</c>).
    /// Every OTHER security header still applies. Use this for an authenticated area that loads
    /// third-party scripts a strict public policy would block (e.g. standard Alpine/htmx from a CDN
    /// needing 'unsafe-eval'), so it doesn't have to weaken the policy the public scan grades.
    /// Empty (default) = the CSP applies to every request.
    /// </summary>
    public string[] CspExcludePathPrefixes { get; set; } = System.Array.Empty<string>();
    public bool UseHsts { get; set; } = true;
    public bool UseXContentTypeOptions { get; set; } = true;
    public bool UseXFrameOptions { get; set; } = true;
    public bool UseReferrerPolicy { get; set; } = true;

    // Permissions-Policy — restrict browser feature access.
    //
    // payment is DELEGATED TO STRIPE rather than blocked. The previous default of
    // "payment=()" disabled the Payment Request API outright, which silently removes
    // Apple Pay / Google Pay from a Stripe Payment Element — a revenue path failing with
    // no error anywhere. Omitting the directive is not a fix either: an unlisted feature
    // defaults to an allowlist of "self", and Stripe's Element runs in a CROSS-ORIGIN
    // iframe (js.stripe.com), so it still would not be permitted.
    //
    // camera / microphone / geolocation stay fully denied. Override per site if one
    // legitimately needs them, or tighten payment to "()" on a site that takes no money.
    public bool UsePermissionsPolicy { get; set; } = true;
    public string PermissionsPolicy { get; set; } =
        "camera=(), microphone=(), geolocation=(), payment=(self \"https://js.stripe.com\")";

    // Cross-Origin-Opener-Policy — isolates the browsing context to prevent cross-origin
    // opener attacks (e.g. Spectre-style side-channel via window.opener).
    public bool UseCrossOriginOpenerPolicy { get; set; } = true;
    public string CrossOriginOpenerPolicy { get; set; } = "same-origin";

    // Cross-Origin-Resource-Policy — controls which origins may embed OUR responses.
    // "same-origin" is the strictest and also blocks hotlinking of our images/assets.
    // Safe by default: a pull-CDN fetches server-side, which CORP does not police (it is
    // enforced by the browser on cross-origin no-cors subresource loads). Relax to
    // "same-site" if assets must be embedded from a sibling subdomain, or "cross-origin"
    // if a resource is deliberately public.
    public bool UseCrossOriginResourcePolicy { get; set; } = true;
    public string CrossOriginResourcePolicy { get; set; } = "same-origin";

    /// <summary>
    /// Sends <c>Cross-Origin-Embedder-Policy</c>. <b>Off by default, and a site turns it on</b> (SEC-020) after checking
    /// that nothing on the pages it covers embeds a cross-origin iframe that does not opt in.
    /// <para>
    /// Measured in Chrome on 2026-12-04, with the estate's real third parties: Turnstile (its iframe sends COEP
    /// <c>require-corp</c> and CORP <c>cross-origin</c>), the site CDN workers (CORP <c>cross-origin</c> and CORS), the
    /// Cloudflare Web Analytics beacon and OpenStreetMap tiles all keep working under <c>credentialless</c>. Stripe
    /// Elements does not: its iframes on js.stripe.com send neither header, so under any COEP the card field never
    /// appears. That is why it is opt-in - this package floats on <c>1.*</c>, and a default that silently took away a
    /// site's checkout is a far worse failure than the Low scanner finding (ZAP 90004) that a missing header earns. A
    /// page that mounts Stripe Elements goes in <see cref="CoepExcludePathPrefixes"/>.
    /// </para>
    /// </summary>
    public bool UseCrossOriginEmbedderPolicy { get; set; } = false;

    /// <summary>
    /// The policy sent when <see cref="UseCrossOriginEmbedderPolicy"/> is on. <c>credentialless</c> (the default) loads a
    /// cross-origin subresource without cookies instead of demanding it opts in. <c>require-corp</c> also blocks
    /// js.stripe.com's own script, which sends no CORP header, and buys these sites nothing <c>credentialless</c> does not:
    /// ZAP 90004 passes both. Safari ignores <c>credentialless</c> (an unknown value is <c>unsafe-none</c>), so it breaks
    /// nothing there. Any other value fails at start-up - a browser reads a misspelling as no policy at all.
    /// </summary>
    [AllowedValues("credentialless", "require-corp", "unsafe-none")]
    public string CrossOriginEmbedderPolicy { get; set; } = "credentialless";

    /// <summary>
    /// Request path prefixes that get no <c>Cross-Origin-Embedder-Policy</c> (case-insensitive, whole segments, e.g.
    /// <c>/Checkout</c>): the pages that embed an iframe which sends no COEP and CORP of its own - Stripe Elements above
    /// all, or a third-party embed. Every other header still applies there. Empty (default) = every response.
    /// </summary>
    public string[] CoepExcludePathPrefixes { get; set; } = System.Array.Empty<string>();
}
