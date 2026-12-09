using System.Collections.Concurrent;
using HandlebarsDotNet;
using Microsoft.Extensions.Logging;

namespace Smaoin.Shared.Email;

/// <summary>
/// Renders <c>{name}.hbs</c> from the template folder with Handlebars, compiling each template once.
/// <para>
/// Registered as a singleton (<c>AddSmaoinEmailTemplates</c>), so every request sending an email shares the cache of
/// compiled templates: it is a <see cref="ConcurrentDictionary{TKey, TValue}"/>. A plain Dictionary written by two
/// first renders at once could throw, lose an entry, or hand back another template.
/// </para>
/// <para>
/// What this renders is sent, so it never renders a blank email: a missing template throws
/// <see cref="FileNotFoundException"/>, and a blank template file, or a template that renders to nothing but
/// whitespace for this model, throws <see cref="InvalidOperationException"/>. A failure is not cached; the next
/// render tries again.
/// </para>
/// <para>
/// Helpers and partials. Built with a configuration callback, the service compiles on its OWN Handlebars environment
/// (<see cref="Handlebars.Create"/>) and hands it to the callback first, so a site's helpers (<c>{{lines Message}}</c>)
/// are registered there - never on the process-wide environment, where every other user of Handlebars sees them and
/// anyone can replace them. Without one it compiles on the global environment, as it always has.
/// </para>
/// </summary>
public sealed class HandlebarsEmailTemplateService : IEmailTemplateService
{
    private readonly ILogger<HandlebarsEmailTemplateService> _logger;
    private readonly ConcurrentDictionary<string, HandlebarsTemplate<object, object>> _cache = new(StringComparer.Ordinal);
    private readonly string _templateDirectory;
    private readonly IHandlebars? _handlebars;

    /// <summary>Compiles on Handlebars' global environment - the behaviour before helpers could be registered here.</summary>
    public HandlebarsEmailTemplateService(
        string templateDirectory,
        ILogger<HandlebarsEmailTemplateService> logger)
    {
        _templateDirectory = templateDirectory;
        _logger = logger;
    }

    /// <summary>
    /// Compiles on an environment of its own, which <paramref name="configureHandlebars"/> is given first to register
    /// the site's helpers and partials on. Nothing it registers reaches the global environment, nor anything registered
    /// there this one.
    /// </summary>
    public HandlebarsEmailTemplateService(
        string templateDirectory,
        ILogger<HandlebarsEmailTemplateService> logger,
        Action<IHandlebars> configureHandlebars)
        : this(templateDirectory, logger)
    {
        ArgumentNullException.ThrowIfNull(configureHandlebars);
        _handlebars = Handlebars.Create();
        configureHandlebars(_handlebars);
    }

    public string Render(string templateName, object model)
    {
        // Two first renders at once may both compile; one result is kept, and both are the same template.
        var template = _cache.GetOrAdd(templateName, Compile);

        var rendered = template(model);
        if (string.IsNullOrWhiteSpace(rendered))
            throw new InvalidOperationException(
                $"Email template '{templateName}' rendered nothing for this model, and a blank email must never be sent.");
        return rendered;
    }

    private HandlebarsTemplate<object, object> Compile(string templateName)
    {
        var path = Path.Combine(_templateDirectory, $"{templateName}.hbs");
        if (!File.Exists(path))
            throw new FileNotFoundException($"Email template '{templateName}' not found at {path}.");

        var source = File.ReadAllText(path);
        if (string.IsNullOrWhiteSpace(source))
            throw new InvalidOperationException(
                $"Email template '{templateName}' at {path} is blank, and a blank email must never be sent.");

        var template = _handlebars is null ? Handlebars.Compile(source) : _handlebars.Compile(source);
        _logger.LogDebug("Compiled email template {TemplateName}", templateName);
        return template;
    }
}
