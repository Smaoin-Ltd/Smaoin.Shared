namespace Smaoin.Shared.Captcha;

/// <summary>
/// Pass-through captcha verifier for environments where Turnstile is not configured (Development,
/// or before the tst Key Vault secret lands). Always reports success so public forms keep working —
/// no widget is rendered in that case, so there is no token to check. Registered in place of the
/// real <see cref="TurnstileVerificationService"/> when <c>Turnstile:SecretKey</c> is absent
/// (see <c>ServiceCollectionExtensions.AddSmaoinCaptchaNoOp</c>). tst/prod use the real verifier.
/// </summary>
public sealed class NoOpCaptchaVerificationService : ICaptchaVerificationService
{
    /// <inheritdoc />
    public Task<bool> ValidateAsync(string token, CancellationToken cancellationToken = default)
        => Task.FromResult(true);
}
