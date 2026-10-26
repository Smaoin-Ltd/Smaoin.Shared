using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;

namespace Smaoin.Shared.Captcha;

/// <inheritdoc cref="ICaptchaFormGuard"/>
public sealed class CaptchaFormGuard(ICaptchaVerificationService verifier, ILogger<CaptchaFormGuard> logger) : ICaptchaFormGuard
{
    /// <summary>The form field Cloudflare's widget posts the token in.</summary>
    public const string TokenField = "cf-turnstile-response";

    /// <summary>The form-level error a refusal adds, unless the site words its own.</summary>
    public const string DefaultErrorMessage = "Please complete the security check and try again.";

    /// <summary>
    /// The token from what a form posted in <see cref="TokenField"/>: the FIRST value that is not blank. Cloudflare's
    /// widget adds its own field beside one a page names, so the token can arrive twice - and read as one string the
    /// two join with a comma, which Cloudflare rejects: every sign-up then fails "complete the check". A value
    /// already joined that way is split. Empty when there is none.
    /// </summary>
    public static string TokenFrom(StringValues posted)
    {
        foreach (var value in posted)
        {
            if (string.IsNullOrWhiteSpace(value)) continue;
            foreach (var part in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                return part;
        }
        return string.Empty;
    }

    public Task<bool> VerifyAsync(HttpRequest request, ModelStateDictionary modelState, CancellationToken cancellationToken = default) =>
        VerifyAsync(request, modelState, DefaultErrorMessage, cancellationToken);

    public async Task<bool> VerifyAsync(HttpRequest request, ModelStateDictionary modelState, string errorMessage, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(modelState);
        ArgumentException.ThrowIfNullOrWhiteSpace(errorMessage);

        try
        {
            var token = request.HasFormContentType
                ? TokenFrom((await request.ReadFormAsync(cancellationToken).ConfigureAwait(false))[TokenField])
                : string.Empty;

            // The verifier decides even an empty token: Turnstile refuses it without a call, and the pass-through
            // verifier a developer runs without keys (no widget, so no token) lets it through.
            if (await verifier.ValidateAsync(token, cancellationToken).ConfigureAwait(false))
                return true;

            if (token.Length == 0)
                logger.LogWarning("Captcha refused on {Path}: the form carried no token", request.Path);
            else
                logger.LogWarning("Captcha refused on {Path}: the token was rejected", request.Path);
        }
        catch (Exception ex) when (!(ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            // Fail CLOSED (ERR-004): a check that could not be made is not a pass. The caller cancelling is not a
            // failed check and propagates (ERR-005) - written out here because this public package depends on nothing
            // of ours, Smaoin.Shared.Configuration's IsCancellationOf included.
            logger.LogError(ex, "Captcha check on {Path} could not be made, so the form is refused", request.Path);
        }

        modelState.AddModelError(string.Empty, errorMessage);
        return false;
    }
}
