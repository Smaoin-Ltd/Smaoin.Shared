using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Smaoin.Shared.Captcha;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSmaoinTurnstile(this IServiceCollection services)
    {
        services.AddOptions<TurnstileOptions>()
            .BindConfiguration(TurnstileOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        // SEC-26: cap the siteverify call so a slow/hung Cloudflare response can't pin the
        // abuse-gating request for the default 100s (DoS amplifier).
        services.AddHttpClient(TurnstileVerificationService.HttpClientName)
            .ConfigureHttpClient((sp, client) =>
                client.Timeout = System.TimeSpan.FromSeconds(
                    sp.GetRequiredService<IOptions<TurnstileOptions>>().Value.TimeoutSeconds));
        services.AddTransient<ICaptchaVerificationService, TurnstileVerificationService>();
        services.TryAddTransient<ICaptchaFormGuard, CaptchaFormGuard>();
        return services;
    }

    /// <summary>
    /// Registers the pass-through <see cref="NoOpCaptchaVerificationService"/> as the
    /// <see cref="ICaptchaVerificationService"/> — use when Turnstile is not configured (Development,
    /// or before the tst secret lands) so public forms stay usable. The mirror of
    /// <see cref="AddSmaoinTurnstile"/>; register one or the other on the Turnstile:SecretKey check -
    /// or let <see cref="AddSmaoinCaptcha"/> make that check, which refuses to start outside Development.
    /// </summary>
    public static IServiceCollection AddSmaoinCaptchaNoOp(this IServiceCollection services)
    {
        services.AddSingleton<ICaptchaVerificationService, NoOpCaptchaVerificationService>();
        services.TryAddTransient<ICaptchaFormGuard, CaptchaFormGuard>();
        return services;
    }

    /// <summary>
    /// The captcha, decided at start-up the way the estate's sites each wrote it by hand (CFG-003):
    /// <list type="bullet">
    /// <item>both <c>Turnstile:SiteKey</c> and <c>Turnstile:SecretKey</c> set: verify for real
    /// (<see cref="AddSmaoinTurnstile"/>), in every environment;</item>
    /// <item>a key missing in <b>Development</b>: let forms through unverified (<see cref="AddSmaoinCaptchaNoOp"/>), so a
    /// developer without keys can still use them;</item>
    /// <item>a key missing <b>anywhere else</b> - tst, staging, production: refuse to start, with a message naming
    /// what to set. The pass-through there would remove every bit of bot protection while nothing looked wrong: the
    /// forms work, the pages render, and the first sign is the junk.</item>
    /// </list>
    /// Either way <see cref="ICaptchaFormGuard"/> is registered. A blank value counts as missing - a site key with no
    /// secret verifies nothing.
    /// <code>builder.Services.AddSmaoinCaptcha(builder.Configuration, builder.Environment);</code>
    /// </summary>
    /// <exception cref="InvalidOperationException">A key is missing outside Development.</exception>
    public static IServiceCollection AddSmaoinCaptcha(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        var section = configuration.GetSection(TurnstileOptions.SectionName);
        var missing = new[] { nameof(TurnstileOptions.SiteKey), nameof(TurnstileOptions.SecretKey) }
            .Where(key => string.IsNullOrWhiteSpace(section[key]))
            .ToArray();

        if (missing.Length == 0) return services.AddSmaoinTurnstile();
        if (environment.IsDevelopment()) return services.AddSmaoinCaptchaNoOp();

        throw new InvalidOperationException(RefusalMessage(missing, environment.EnvironmentName));
    }

    /// <summary>What to tell whoever is looking at a container that will not come up. Names the settings, never a value.</summary>
    private static string RefusalMessage(string[] missing, string environment)
    {
        var section = TurnstileOptions.SectionName;
        var settings = string.Join(" and ", missing.Select(key => $"{section}:{key}"));
        return $"Turnstile is not configured ({settings} {(missing.Length == 1 ? "is" : "are")} missing), and this is "
             + $"'{environment}', not Development. Starting anyway would serve this site's public forms with no bot "
             + "protection at all - nothing would look wrong, and the first sign would be the junk it let through. Set "
             + $"both {section}:{nameof(TurnstileOptions.SiteKey)} and {section}:{nameof(TurnstileOptions.SecretKey)} - the "
             + $"Key Vault secrets {section}--{nameof(TurnstileOptions.SiteKey)} and {section}--{nameof(TurnstileOptions.SecretKey)}, "
             + $"or the site key in appsettings.{environment}.json - and restart.";
    }
}
