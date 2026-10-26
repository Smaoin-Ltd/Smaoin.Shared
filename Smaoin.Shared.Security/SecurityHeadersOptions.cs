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

    // Cross-Origin-Embedder-Policy — OFF BY DEFAULT, deliberately.
    //
    // "require-corp" demands that EVERY cross-origin subresource sends CORP or CORS.
    // The estate sites embed Stripe (js.stripe.com, checkout.stripe.com), Cloudflare
    // Turnstile (challenges.cloudflare.com), cdnjs, jsdelivr and Google Fonts. Several of
    // those do not send CORP, so switching this on would break payments and the captcha —
    // i.e. checkout and every contact form — to silence a LOW-severity scanner finding.
    // That is a bad trade, so it is opt-in per site AFTER verifying each third party.
    // "credentialless" is the gentler option if you do want isolation.
    public bool UseCrossOriginEmbedderPolicy { get; set; } = false;
    public string CrossOriginEmbedderPolicy { get; set; } = "require-corp";
}
