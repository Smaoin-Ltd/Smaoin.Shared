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
    /// <returns><c>true</c> when the gate is on: put it in front of the site's sender only then.</returns>
    public static bool AddSmaoinMailGate(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        if (environment.IsProduction()) return false;
        services.AddOptions<MailGateOptions>().Bind(configuration.GetSection(MailGateOptions.SectionName));
        services.AddSingleton<MailGate>();
        return true;
    }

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
