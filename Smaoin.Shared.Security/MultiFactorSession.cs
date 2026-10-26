using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Smaoin.Shared.Security;

/// <summary>
/// Whether THIS session signed in with a second factor - not merely whether the account has one enrolled. Identity
/// writes the <c>amr=mfa</c> claim (RFC 8176) when it accepts an authenticator or recovery code; a role that must be
/// multi-factor (Admin) is checked with that claim, so a password, an emailed code or a magic link alone never opens
/// it, whatever path the session took.
/// <para>
/// Identity rebuilds the cookie's principal from the database each time it re-validates the security stamp, and the
/// database does not know how the session signed in - the rebuilt principal has no <c>amr</c>.
/// <see cref="AddSmaoinMultiFactorSessions"/> carries the claim across, or a multi-factor role would be thrown out at
/// the first re-validation.
/// </para>
/// <para>
/// A proof's lifetime (SEC-003 / SEC-006). <c>amr</c> alone has no time on it, so with a long sliding cookie and the
/// carry above, one proof lasts as long as the cookie. A site that opts in with
/// <see cref="AddSmaoinMultiFactorProofLifetime"/> stamps WHEN the factor was proved (<see cref="ProvedAtClaim"/>),
/// carries it across the refresh without renewing it, and asks for a recent proof with
/// <see cref="RequireRecentMultiFactorRole"/>. Until a site opts in nothing here changes.
/// </para>
/// </summary>
public static class MultiFactorSession
{
    /// <summary>The authentication-methods claim type (RFC 8176).</summary>
    public const string AuthenticationMethodClaim = "amr";

    /// <summary>The value Identity gives a sign-in that passed a second factor.</summary>
    public const string MultiFactor = "mfa";

    /// <summary>When the second factor was proved, in Unix seconds - the OpenID Connect <c>auth_time</c> claim.</summary>
    public const string ProvedAtClaim = "auth_time";

    /// <summary>True when <paramref name="user"/> passed a second factor in this session.</summary>
    public static bool Proved(ClaimsPrincipal user) => user.HasClaim(AuthenticationMethodClaim, MultiFactor);

    /// <summary>In <paramref name="role"/> AND multi-factor this session: use it wherever the role grants power.</summary>
    public static bool IsVerifiedInRole(ClaimsPrincipal user, string role) => user.IsInRole(role) && Proved(user);

    /// <summary>The claim to sign someone in with once they have just proved an authenticator code (on enrolling one, say).</summary>
    public static Claim ProvedClaim() => new(AuthenticationMethodClaim, MultiFactor);

    /// <summary>A policy for a multi-factor role: signed in, in <paramref name="role"/>, and multi-factor this session.</summary>
    public static AuthorizationPolicyBuilder RequireMultiFactorRole(this AuthorizationPolicyBuilder policy, string role) =>
        policy.RequireAuthenticatedUser().RequireRole(role).RequireClaim(AuthenticationMethodClaim, MultiFactor);

    /// <summary>Copies <paramref name="current"/>'s authentication-method claims onto <paramref name="refreshed"/>.</summary>
    public static void CarryAuthenticationMethod(ClaimsPrincipal? current, ClaimsPrincipal? refreshed)
    {
        if (current is null || refreshed?.Identity is not ClaimsIdentity identity) return;
        foreach (var claim in current.FindAll(AuthenticationMethodClaim))
            if (!identity.HasClaim(claim.Type, claim.Value))
                identity.AddClaim(new Claim(claim.Type, claim.Value));
    }

    /// <summary>
    /// Keeps <c>amr</c> on the session when Identity re-validates the security stamp. Chains any
    /// <see cref="SecurityStampValidatorOptions.OnRefreshingPrincipal"/> the site already set.
    /// </summary>
    public static IServiceCollection AddSmaoinMultiFactorSessions(this IServiceCollection services) =>
        services.Configure<SecurityStampValidatorOptions>(options =>
        {
            var earlier = options.OnRefreshingPrincipal;
            options.OnRefreshingPrincipal = async context =>
            {
                CarryAuthenticationMethod(context.CurrentPrincipal, context.NewPrincipal);
                if (earlier is not null) await earlier(context);
            };
        });

    // ── The proof's lifetime (opt-in) ──────────────────────────────────────────────────────────────

    /// <summary>When <paramref name="user"/> proved the second factor, or null when the session does not say.</summary>
    public static DateTimeOffset? ProvedAt(ClaimsPrincipal user) =>
        long.TryParse(user.FindFirst(ProvedAtClaim)?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : null;

    /// <summary>
    /// True when <paramref name="user"/> passed a second factor in this session no more than <paramref name="lifetime"/>
    /// before <paramref name="now"/>. A proof that does not say when it was made is not recent. For code that gates power
    /// outside a policy (middleware, a page check) - pass <see cref="TimeProvider.GetUtcNow"/>.
    /// </summary>
    public static bool ProvedWithin(ClaimsPrincipal user, TimeSpan lifetime, DateTimeOffset now) =>
        Proved(user) && ProvedAt(user) is { } provedAt && now - provedAt <= lifetime;

    /// <summary>
    /// Records when the second factor was proved, on a principal being signed in. A principal without <c>amr=mfa</c>
    /// gets nothing; one that already says when keeps it. A re-issue of a session that had proved it
    /// (<c>RefreshSignInAsync</c>, enrolling again - both carry <c>amr</c> but not the time) keeps the ORIGINAL time
    /// from <paramref name="current"/>: stamping "now" there would renew the lifetime on every re-issue.
    /// <para>
    /// So when a proof has run out, sign the user out before they prove the factor again - otherwise the new sign-in
    /// is read as a re-issue and inherits the old time.
    /// </para>
    /// <see cref="AddSmaoinMultiFactorProofLifetime"/> calls this from the application cookie's <c>OnSigningIn</c>.
    /// </summary>
    public static void StampProofTime(ClaimsPrincipal? signingIn, ClaimsPrincipal? current, DateTimeOffset now)
    {
        if (signingIn?.Identity is not ClaimsIdentity identity
            || !Proved(signingIn)
            || signingIn.HasClaim(c => c.Type == ProvedAtClaim))
            return;

        var provedAt = current is not null && Proved(current) && ProvedAt(current) is { } earlier ? earlier : now;
        identity.AddClaim(TimeClaim(provedAt));
    }

    /// <summary>
    /// <see cref="CarryAuthenticationMethod"/>, plus WHEN the factor was proved: copies both from
    /// <paramref name="current"/> onto the principal Identity rebuilt from the database - carried, never renewed.
    /// </summary>
    public static void CarryProof(ClaimsPrincipal? current, ClaimsPrincipal? refreshed)
    {
        CarryAuthenticationMethod(current, refreshed);
        if (current is null || refreshed?.Identity is not ClaimsIdentity identity) return;
        if (!identity.HasClaim(c => c.Type == ProvedAtClaim) && ProvedAt(current) is { } provedAt)
            identity.AddClaim(TimeClaim(provedAt));
    }

    /// <summary>
    /// Signed in, multi-factor this session, and proved no more than <paramref name="lifetime"/> ago. Needs
    /// <see cref="AddSmaoinMultiFactorProofLifetime"/>; without it the policy refuses everyone (fails closed).
    /// </summary>
    public static AuthorizationPolicyBuilder RequireRecentMultiFactor(this AuthorizationPolicyBuilder policy, TimeSpan lifetime) =>
        policy.RequireAuthenticatedUser()
              .RequireClaim(AuthenticationMethodClaim, MultiFactor)
              .AddRequirements(new RecentMultiFactorRequirement(lifetime));

    /// <summary>
    /// <see cref="RequireMultiFactorRole"/> with a lifetime on the proof: signed in, in <paramref name="role"/>, and
    /// proved the second factor no more than <paramref name="lifetime"/> ago. Needs
    /// <see cref="AddSmaoinMultiFactorProofLifetime"/>; without it the policy refuses everyone (fails closed).
    /// </summary>
    public static AuthorizationPolicyBuilder RequireRecentMultiFactorRole(this AuthorizationPolicyBuilder policy, string role, TimeSpan lifetime) =>
        policy.RequireRole(role).RequireRecentMultiFactor(lifetime);

    /// <summary>
    /// Opts a site into the proof lifetime. Wires three things, each order-independent:
    /// <list type="bullet">
    /// <item>the Identity application cookie's <c>OnSigningIn</c> stamps <see cref="ProvedAtClaim"/> (<see cref="StampProofTime"/>),
    /// chaining any hook already set and keeping Identity's own <c>Events</c> object (a post-configure, so it runs
    /// after <c>AddIdentity</c> and <c>ConfigureApplicationCookie</c> wherever this call sits);</item>
    /// <item>the security-stamp refresh carries <c>amr</c> and the time across (<see cref="CarryProof"/>) - this
    /// includes what <see cref="AddSmaoinMultiFactorSessions"/> does, and calling both is harmless;</item>
    /// <item>the handler that judges <see cref="RecentMultiFactorRequirement"/> against <see cref="TimeProvider"/>.</item>
    /// </list>
    /// A cookie whose events come from <c>EventsType</c> replaces the <c>Events</c> object at run time and loses the
    /// stamp; Identity does not set one.
    /// </summary>
    public static IServiceCollection AddSmaoinMultiFactorProofLifetime(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IAuthorizationHandler, RecentMultiFactorHandler>());

        services.AddOptions<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme)
            .PostConfigure<TimeProvider>((options, clock) =>
            {
                var earlier = options.Events.OnSigningIn;
                options.Events.OnSigningIn = async context =>
                {
                    StampProofTime(context.Principal, context.HttpContext.User, clock.GetUtcNow());
                    await earlier(context).ConfigureAwait(false);
                };
            });

        services.Configure<SecurityStampValidatorOptions>(options =>
        {
            var earlier = options.OnRefreshingPrincipal;
            options.OnRefreshingPrincipal = async context =>
            {
                CarryProof(context.CurrentPrincipal, context.NewPrincipal);
                if (earlier is not null) await earlier(context).ConfigureAwait(false);
            };
        });

        return services;
    }

    private static Claim TimeClaim(DateTimeOffset at) =>
        new(ProvedAtClaim, at.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture), ClaimValueTypes.Integer64);
}
