namespace Smaoin.Shared.Security;

/// <summary>
/// Fluent builder for a Content-Security-Policy string.
///
/// The whole reason this exists: the env CDN host must appear in EVERY asset-fetch directive
/// (script-src / style-src / font-src / img-src, and media-src when asked for) so a site serves ALL of its own assets
/// from its OWN CDN — cdn-tst in tst, cdn.&lt;domain&gt; in prod. Every site used to hand-roll its CSP, and
/// they kept getting this wrong (a directive left as <c>'self'</c>-only silently blocks css/fonts
/// from the CDN). Passing the CDN host to the constructor guarantees it lands in all of them.
///
/// Nonce handling stays with <see cref="SecurityHeadersMiddleware"/>: <see cref="ScriptNonce"/> /
/// <see cref="StyleNonce"/> emit the literal token <c>'nonce-{nonce}'</c>, and the middleware
/// replaces <c>{nonce}</c> per request when <see cref="SecurityHeadersOptions.UseNonce"/> is set.
/// So the built string is static per process (CDN host + site origins) with a per-request nonce.
///
/// Set the result on <see cref="SecurityHeadersOptions.ContentSecurityPolicy"/>; the middleware
/// applies it (and honours <see cref="SecurityHeadersOptions.CspExcludePathPrefixes"/> for areas
/// like <c>/Admin</c> that load third-party scripts a strict policy would block).
///
/// A directive is written only when it means something the default does not: <c>media-src</c> and
/// <c>worker-src</c> appear when asked for (<see cref="Media"/>, <see cref="Worker"/>), and anything the builder has
/// no method for goes through <see cref="Raw"/>.
/// </summary>
public sealed class CspBuilder
{
    private readonly string _cdn;                 // bare host, e.g. "https://cdn-tst.example.com" (or "")
    private readonly List<string> _script  = new();
    private readonly List<string> _style   = new();
    private readonly List<string> _font    = new();
    private readonly List<string> _img     = new();
    private readonly List<string> _media   = new();
    private readonly List<string> _connect = new();
    private readonly List<string> _frame   = new();
    private readonly List<string> _worker  = new();
    private readonly List<string> _raw     = new();
    private bool _scriptNonce, _styleNonce, _styleUnsafeInline, _styleAttrUnsafeInline;
    private bool _mediaAsked, _workerAsked, _frameWithoutSelf;
    private string _defaultSrc     = "'self'";
    private string _frameAncestors = "'self'";
    private string _objectSrc      = "'none'";
    private string _baseUri        = "'self'";
    private string _formAction     = "'self'";

    /// <summary>Start a policy. <paramref name="cdnHost"/> (e.g. SiteSettings:CdnBaseUrl) is added to
    /// script/style/font/img (and media, when asked for) automatically; null/empty adds nothing (dev / same-origin
    /// assets).</summary>
    public CspBuilder(string? cdnHost = null)
        => _cdn = (cdnHost ?? string.Empty).Trim().TrimEnd('/');

    /// <summary>Extra script-src origins (e.g. Stripe, Turnstile, GA). 'self' + the CDN are implicit.</summary>
    public CspBuilder Script(params string[] sources)  { _script.AddRange(sources);  return this; }
    public CspBuilder Style(params string[] sources)   { _style.AddRange(sources);   return this; }
    public CspBuilder Font(params string[] sources)    { _font.AddRange(sources);    return this; }
    public CspBuilder Img(params string[] sources)     { _img.AddRange(sources);     return this; }

    /// <summary>
    /// Emit <c>media-src</c> - audio and video - with 'self', the CDN and these sources (blob storage, say). Without
    /// it, media falls back to <c>default-src</c>, so a recording on the CDN is refused. A site that plays recordings
    /// appends its own media-src to the built string.
    /// </summary>
    public CspBuilder Media(params string[] sources)   { _mediaAsked = true; _media.AddRange(sources); return this; }

    /// <summary>Extra connect-src origins. The CDN is NOT auto-added here — asset loads don't use
    /// connect-src; pass the CDN host explicitly only if the app fetches/XHRs from it.</summary>
    public CspBuilder Connect(params string[] sources) { _connect.AddRange(sources); return this; }
    public CspBuilder Frame(params string[] sources)   { _frame.AddRange(sources);   return this; }

    /// <summary>
    /// Drop <c>'self'</c> from <c>frame-src</c>, for a site that frames only its vendors (Turnstile, Stripe) and never
    /// its own pages. With no <see cref="Frame"/> sources either, <c>frame-src 'none'</c>.
    /// </summary>
    public CspBuilder FrameWithoutSelf()               { _frameWithoutSelf = true; return this; }

    /// <summary>
    /// Emit <c>worker-src</c> with 'self' and these sources. Only when asked for: without it, a worker falls back to
    /// <c>script-src</c>, which already allows 'self'. (It was always written, as <c>worker-src 'self'</c>, before
    /// 2026-10-17.) For <c>worker-src 'none'</c>, use <see cref="Raw"/>.
    /// </summary>
    public CspBuilder Worker(params string[] sources)  { _workerAsked = true; _worker.AddRange(sources); return this; }

    /// <summary>
    /// The escape hatch: one directive written exactly as given - <c>"manifest-src 'none'"</c>,
    /// <c>"upgrade-insecure-requests"</c>, <c>"worker-src 'none'"</c>. It replaces any directive of the same name the
    /// builder would write. One directive per call: a <c>;</c> or a line break is refused, so it cannot smuggle a
    /// second directive past review or split the header.
    /// </summary>
    public CspBuilder Raw(string directive)
    {
        if (string.IsNullOrWhiteSpace(directive))
            throw new ArgumentException("A raw CSP directive cannot be empty.", nameof(directive));
        if (directive.IndexOfAny([';', '\r', '\n']) >= 0)
            throw new ArgumentException("A raw CSP directive is one directive: no ';' and no line breaks.", nameof(directive));

        _raw.Add(directive.Trim());
        return this;
    }

    /// <summary>Add <c>'nonce-{nonce}'</c> to script-src (requires UseNonce on the options).</summary>
    public CspBuilder ScriptNonce()          { _scriptNonce = true;  return this; }
    /// <summary>Add <c>'nonce-{nonce}'</c> to style-src. Mutually exclusive with <see cref="StyleUnsafeInline"/>.</summary>
    public CspBuilder StyleNonce()           { _styleNonce = true;   return this; }
    /// <summary>Add <c>'unsafe-inline'</c> to style-src (inline &lt;style&gt; blocks / framework style bindings).</summary>
    public CspBuilder StyleUnsafeInline()    { _styleUnsafeInline = true; return this; }
    /// <summary>Emit <c>style-src-attr 'unsafe-inline'</c> — permits inline <c>style=</c> ATTRIBUTES
    /// (e.g. a honeypot display:none, inline-SVG sizing) while style-src itself stays strict.</summary>
    public CspBuilder StyleAttrUnsafeInline(){ _styleAttrUnsafeInline = true; return this; }

    public CspBuilder DefaultSrc(string value)     { _defaultSrc = value;     return this; }
    public CspBuilder FrameAncestors(string value) { _frameAncestors = value; return this; }
    public CspBuilder ObjectSrc(string value)      { _objectSrc = value;      return this; }
    public CspBuilder BaseUri(string value)        { _baseUri = value;        return this; }
    public CspBuilder FormAction(string value)     { _formAction = value;     return this; }

    public string Build()
    {
        var directives = new List<string> { "default-src " + _defaultSrc };

        directives.Add(Fetch("script-src", _scriptNonce ? "'nonce-{nonce}'" : null, cdn: true, _script));

        var styleKeyword = _styleNonce ? "'nonce-{nonce}'" : _styleUnsafeInline ? "'unsafe-inline'" : null;
        directives.Add(Fetch("style-src", styleKeyword, cdn: true, _style));
        if (_styleAttrUnsafeInline) directives.Add("style-src-attr 'unsafe-inline'");

        directives.Add(Fetch("font-src", null, cdn: true, _font));
        directives.Add(Fetch("img-src", null, cdn: true, _img));
        if (_mediaAsked) directives.Add(Fetch("media-src", null, cdn: true, _media));
        directives.Add(Fetch("connect-src", null, cdn: false, _connect));
        directives.Add(Fetch("frame-src", null, cdn: false, _frame, self: !_frameWithoutSelf));
        if (_workerAsked) directives.Add(Fetch("worker-src", null, cdn: false, _worker));

        directives.Add("frame-ancestors " + _frameAncestors);
        directives.Add("object-src " + _objectSrc);
        directives.Add("base-uri " + _baseUri);
        directives.Add("form-action " + _formAction);

        // A raw directive replaces the builder's own of the same name (directive names are case-insensitive).
        var replaced = new HashSet<string>(_raw.Select(NameOf), StringComparer.OrdinalIgnoreCase);
        directives.RemoveAll(d => replaced.Contains(NameOf(d)));
        directives.AddRange(_raw);

        return string.Join("; ", directives) + ";";
    }

    private static string NameOf(string directive)
    {
        var space = directive.IndexOf(' ');
        return space < 0 ? directive : directive[..space];
    }

    private string Fetch(string name, string? keyword, bool cdn, List<string> extras, bool self = true)
    {
        var sources = new List<string>();
        if (self) sources.Add("'self'");
        if (keyword is not null) sources.Add(keyword);
        if (cdn && _cdn.Length > 0) sources.Add(_cdn);
        // Skip empty/whitespace sources so a config value that isn't set (e.g. Cdn:BaseUrl or
        // ApiBaseUrl in Development, passed into connect-src) doesn't inject a stray blank token.
        sources.AddRange(extras.Where(e => !string.IsNullOrWhiteSpace(e)).Select(e => e.Trim()));

        return name + " " + (sources.Count == 0 ? "'none'" : string.Join(' ', sources));
    }
}
