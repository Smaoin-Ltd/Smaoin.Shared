using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.DependencyInjection;

namespace Smaoin.Shared.Security;

/// <summary>
/// Puts this request's CSP nonce on every server-rendered <c>&lt;script&gt;</c> and <c>&lt;style&gt;</c>, so no view
/// has to remember <c>nonce="@Nonce"</c>. It is the same <see cref="INonceService.Nonce"/> that
/// <c>UseSmaoinSecurityHeaders</c> writes into the policy's <c>'nonce-{nonce}'</c> token, so the two always match.
/// <para>
/// A nonce a view sets itself is left alone, so hand-written ones keep working. A bare <c>nonce</c> or a blank one is
/// not a nonce: it is filled in, as it would otherwise go out empty and the browser would block the tag (E-228).
/// </para>
/// <para>Register in <c>_ViewImports.cshtml</c>: <c>@addTagHelper *, Smaoin.Shared.Security</c></para>
/// </summary>
[HtmlTargetElement("script")]
[HtmlTargetElement("style")]
public sealed class NonceTagHelper : TagHelper
{
    /// <summary>After the built-in tag helpers, so it never gets in the way of their <c>asp-*</c> processing.</summary>
    public override int Order => int.MaxValue;

    [ViewContext]
    [HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = null!;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (output.Attributes.TryGetAttribute("nonce", out var own) && !string.IsNullOrWhiteSpace(own.Value?.ToString()))
            return;   // the view set one itself

        var nonce = ViewContext.HttpContext.RequestServices.GetService<INonceService>()?.Nonce;
        if (!string.IsNullOrEmpty(nonce))
            output.Attributes.SetAttribute("nonce", nonce);
    }
}
