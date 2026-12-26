using HandlebarsDotNet;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Smaoin.Shared.Email;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSmaoinEmail(this IServiceCollection services)
    {
        services.AddOptions<EmailOptions>()
            .BindConfiguration(EmailOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        return services;
    }

    /// <summary>
    /// Registers a Microsoft Graph-backed <see cref="IEmailSender"/> (Exchange Online / Entra ID mailbox).
    /// Configuration section: "GraphEmail" (TenantId, ClientId, ClientSecret, SenderPrincipal).
    /// </summary>
    public static IServiceCollection AddSmaoinGraphEmail(this IServiceCollection services)
    {
        services.AddOptions<GraphEmailOptions>()
            .BindConfiguration(GraphEmailOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IEmailSender, GraphEmailSender>();
        return services;
    }

    /// <summary>
    /// Registers the <see cref="MailGate"/> everywhere but Production, from the "MailGate" section. With nothing configured
    /// it allows nobody, so a site that forgets its list sends no mail rather than everyone's.
    /// </summary>
    /// <param name="alsoAllowed">Addresses the site already keeps in its own settings or vault, such as the admin who signs in by emailed code. Blanks are ignored.</param>
    /// <returns><c>true</c> when the gate is on: put it in front of the site's sender only then.</returns>
    public static bool AddSmaoinMailGate(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment, params string?[] alsoAllowed)
    {
        if (environment.IsProduction()) return false;
        services.AddOptions<MailGateOptions>().Bind(configuration.GetSection(MailGateOptions.SectionName))
            .Configure(o => o.AllowedRecipients.AddRange(alsoAllowed.OfType<string>()));
        services.AddSingleton<MailGate>();
        return true;
    }

    /// <summary>
    /// Everywhere but Production, puts the <see cref="MailGate"/> in front of the <see cref="IEmailSender"/> already
    /// registered, so the site emails only <c>MailGate:AllowedRecipients</c> (E-237). Production keeps its plain sender.
    /// Call it straight after the sender is registered and before <c>AddSmaoinE2eEmailCapture</c>, so the journeys' own
    /// mail is captured before the gate sees it. A site with a sender of its own calls <see cref="AddSmaoinMailGate"/>.
    /// </summary>
    /// <param name="alsoAllowed">As for <see cref="AddSmaoinMailGate"/>.</param>
    /// <exception cref="InvalidOperationException">No <see cref="IEmailSender"/> is registered yet.</exception>
    public static IServiceCollection AddSmaoinGatedEmail(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment, params string?[] alsoAllowed) =>
        services.AddSmaoinMailGate(configuration, environment, alsoAllowed)
            ? services.DecorateService<IEmailSender>((sp, inner) => new GatedEmailSender(inner, sp.GetRequiredService<MailGate>()))
            : services;

    public static IServiceCollection AddSmaoinEmailTemplates(
        this IServiceCollection services,
        string templateDirectory)
    {
        services.AddSingleton<IEmailTemplateService>(sp =>
            new HandlebarsEmailTemplateService(
                templateDirectory,
                sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<HandlebarsEmailTemplateService>>()));
        return services;
    }

    /// <summary>
    /// The template service on an environment of its own, with the site's helpers and partials registered by
    /// <paramref name="configureHandlebars"/> before anything is compiled - instead of on Handlebars' global
    /// environment, where they leak to every other user of Handlebars in the process:
    /// <code>
    /// services.AddSmaoinEmailTemplates(templatesDir, handlebars =&gt;
    ///     handlebars.RegisterHelper("lines", (output, context, arguments) =&gt; output.WriteSafeString(...)));
    /// </code>
    /// </summary>
    public static IServiceCollection AddSmaoinEmailTemplates(
        this IServiceCollection services,
        string templateDirectory,
        Action<IHandlebars> configureHandlebars)
    {
        ArgumentNullException.ThrowIfNull(configureHandlebars);
        services.AddSingleton<IEmailTemplateService>(sp =>
            new HandlebarsEmailTemplateService(
                templateDirectory,
                sp.GetRequiredService<ILogger<HandlebarsEmailTemplateService>>(),
                configureHandlebars));
        return services;
    }
}
