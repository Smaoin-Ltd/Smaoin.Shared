using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Smaoin.Shared.Passkeys;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Configures Identity's passkeys the Smaoin way, from <c>Passkeys</c>: the person must be verified by the phone
    /// (<c>userVerification: required</c>), the passkey is discoverable (so sign-in needs no username typed first, and a desktop can offer a QR code for a phone), only the
    /// listed origins may ask, and nothing is accepted from inside another site's frame. The site still registers Identity
    /// with a user store that keeps passkeys (the EF store does, from schema version 3).
    /// </summary>
    public static IServiceCollection AddSmaoinPasskeys(this IServiceCollection services)
    {
        services.AddOptions<PasskeysOptions>()
            .BindConfiguration(PasskeysOptions.SectionName)
            .ValidateDataAnnotations()
            .Validate(o => string.IsNullOrEmpty(o.ServerDomain) || (!o.ServerDomain.Contains("://") && !o.ServerDomain.Contains('/') && !o.ServerDomain.Contains(':')),
                "Passkeys:ServerDomain is a bare domain such as example.co.uk: no scheme, path or port.")
            .Validate(o => string.IsNullOrEmpty(o.ServerDomain) || PasskeyOrigins.Normalise(o.ServerDomain, o.AllowedOrigins).All(origin => PasskeyOrigins.Problem(origin) is null),
                "Passkeys:AllowedOrigins must each be https://host with no path (http://localhost is the one exception).")
            .ValidateOnStart();

        services.AddOptions<IdentityPasskeyOptions>().Configure<IOptions<PasskeysOptions>>((identity, ours) =>
        {
            var o = ours.Value;
            var allowed = PasskeyOrigins.Normalise(o.ServerDomain, o.AllowedOrigins);
            identity.ServerDomain = o.ServerDomain;
            identity.UserVerificationRequirement = "required";
            identity.ResidentKeyRequirement = "required";
            // No authenticator attachment: a platform-only rule would hide the QR code a desktop browser shows so a
            // phone can sign the person in (cross-device / hybrid). Null leaves every route open.
            identity.AuthenticatorAttachment = null;
            identity.AuthenticatorTimeout = TimeSpan.FromMinutes(o.TimeoutMinutes);
            identity.ValidateOrigin = context => ValueTask.FromResult(PasskeyOrigins.IsAllowed(context.Origin, context.CrossOrigin, allowed));
        });
        return services;
    }
}
