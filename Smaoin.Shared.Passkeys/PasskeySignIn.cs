using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Smaoin.Shared.Security;

namespace Smaoin.Shared.Passkeys;

/// <summary>How a passkey sign-in ended. Every failure looks the same to the person, so none says which accounts exist.</summary>
public enum PasskeySignInOutcome
{
    /// <summary>Signed in, and counted as the multi-factor proof.</summary>
    Succeeded,

    /// <summary>The passkey, the origin, the challenge or the person's check failed.</summary>
    Failed,

    /// <summary>The account is locked out.</summary>
    LockedOut,

    /// <summary>The account may not sign in yet (an unconfirmed email, say).</summary>
    NotAllowed,
}

/// <summary>
/// Signs a person in with a passkey and counts it as the multi-factor proof (SEC-003). A passkey made and used with the
/// phone's own check (a face, a thumb, the phone's PIN) is a device plus the person, so it stands in for the
/// authenticator app; Identity's <c>PasskeySignInAsync</c> signs in without saying so, which is why this exists.
/// </summary>
public static class PasskeySignIn
{
    /// <summary>
    /// Checks the assertion in <paramref name="credentialJson"/> (the browser's answer, with the challenge Identity kept
    /// from <c>MakePasskeyRequestOptionsAsync</c>), refuses it unless the phone verified the person, saves the passkey's
    /// new use counter, and signs in with <c>amr=mfa</c> on the session. The proof's time is stamped by the cookie's
    /// <c>AddSmaoinMultiFactorProofLifetime</c>. The sign-in cookie is not persistent: it ends with the browser, and the
    /// proof ends after its own lifetime whatever the cookie does.
    /// </summary>
    public static async Task<PasskeySignInOutcome> SignInAsync<TUser>(SignInManager<TUser> signIn, string credentialJson)
        where TUser : class
    {
        var assertion = await signIn.PerformPasskeyAssertionAsync(credentialJson);
        if (!assertion.Succeeded || assertion.User is null || assertion.Passkey is null) return PasskeySignInOutcome.Failed;

        // IdentityPasskeyOptions asks the phone to verify, and Identity refuses an assertion that did not; checked here
        // again because the multi-factor claim rests on it, and a future option change must not quietly weaken it.
        if (!assertion.Passkey.IsUserVerified) return PasskeySignInOutcome.Failed;

        if (await signIn.UserManager.IsLockedOutAsync(assertion.User)) return PasskeySignInOutcome.LockedOut;
        if (!await signIn.CanSignInAsync(assertion.User)) return PasskeySignInOutcome.NotAllowed;

        var saved = await signIn.UserManager.AddOrUpdatePasskeyAsync(assertion.User, assertion.Passkey);
        if (!saved.Succeeded) return PasskeySignInOutcome.Failed;

        await signIn.SignInWithClaimsAsync(assertion.User, isPersistent: false, ProofClaims());
        return PasskeySignInOutcome.Succeeded;
    }

    /// <summary>The claims a passkey sign-in adds: <c>amr=mfa</c>.</summary>
    public static IEnumerable<Claim> ProofClaims() => [MultiFactorSession.ProvedClaim()];
}
