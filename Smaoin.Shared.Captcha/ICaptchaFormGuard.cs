using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Smaoin.Shared.Captcha;

/// <summary>
/// The captcha on a public form, checked the same way on every site (SEC-016): which posted value is the token, what
/// a refusal looks like, and that only a "yes" from <see cref="ICaptchaVerificationService"/> lets the form through.
/// Registered by <see cref="ServiceCollectionExtensions.AddSmaoinCaptcha"/>, <c>AddSmaoinTurnstile</c> and
/// <c>AddSmaoinCaptchaNoOp</c>.
/// <code>
/// if (!await captcha.VerifyAsync(Request, ModelState, cancellationToken)) return Page();
/// </code>
/// </summary>
public interface ICaptchaFormGuard
{
    /// <summary>
    /// True only when the verifier accepted the token posted with <paramref name="request"/>'s form. Otherwise - no
    /// token, a rejected token, or the check itself failing - adds <see cref="CaptchaFormGuard.DefaultErrorMessage"/>
    /// to <paramref name="modelState"/> as a form-level error and returns false. The caller cancelling propagates.
    /// </summary>
    Task<bool> VerifyAsync(HttpRequest request, ModelStateDictionary modelState, CancellationToken cancellationToken = default);

    /// <summary>As <see cref="VerifyAsync(HttpRequest, ModelStateDictionary, CancellationToken)"/>, with the site's own wording for a refusal.</summary>
    Task<bool> VerifyAsync(HttpRequest request, ModelStateDictionary modelState, string errorMessage, CancellationToken cancellationToken = default);
}
