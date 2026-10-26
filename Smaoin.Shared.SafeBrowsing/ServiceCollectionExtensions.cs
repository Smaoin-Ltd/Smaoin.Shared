using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;

namespace Smaoin.Shared.SafeBrowsing;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the Google Safe Browsing API client.
    /// Configuration section: "GoogleSafeBrowsing" (ApiKey, BaseUrl, TimeoutSeconds). The named client's base address
    /// is <see cref="SafeBrowsingOptions.BaseUrl"/>; the service asks the factory for a client per lookup.
    /// <para>
    /// A lookup gives up after <see cref="SafeBrowsingOptions.TimeoutSeconds"/> (PERF-003) and throws - an ordinary
    /// failure, not the caller's cancellation, so a caller that fails open does so promptly. The standard resilience
    /// handler is on with retries OFF for unsafe methods: the lookup is a POST, and although repeating it would do no
    /// harm, a retry only stretches the wait the timeout exists to cap. A timeout surfaces as Polly's
    /// <c>TimeoutRejectedException</c> or HttpClient's <c>TaskCanceledException</c>, depending on which clock fires first.
    /// </para>
    /// </summary>
    public static IServiceCollection AddSmaoinSafeBrowsing(this IServiceCollection services)
    {
        services.AddOptions<SafeBrowsingOptions>()
            .BindConfiguration(SafeBrowsingOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddHttpClient(nameof(SafeBrowsingService), (sp, client) =>
            {
                var options = sp.GetRequiredService<IOptions<SafeBrowsingOptions>>().Value;
                // From the options: this was hard-coded, so a configured BaseUrl was silently ignored. With a trailing
                // slash, or "./threatMatches:find" would resolve beside the last segment ("v4") instead of under it.
                client.BaseAddress = new Uri(options.BaseUrl.EndsWith('/') ? options.BaseUrl : options.BaseUrl + "/");
                // HttpClient's own clock also covers reading the body, which the resilience handler does not see.
                client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
            })
            .AddStandardResilienceHandler()
            .Configure((HttpStandardResilienceOptions resilience, IServiceProvider sp) =>
            {
                var timeout = TimeSpan.FromSeconds(sp.GetRequiredService<IOptions<SafeBrowsingOptions>>().Value.TimeoutSeconds);
                // Covers a thrown attempt (refused connection, attempt timeout) as well as an error status - but only
                // from Microsoft.Extensions.Http.Resilience 9.10: 9.5.0 still retried a POST whose attempt threw.
                // A_lookup_that_cannot_connect_is_not_retried holds it.
                resilience.Retry.DisableForUnsafeHttpMethods();
                resilience.AttemptTimeout.Timeout      = timeout;
                resilience.TotalRequestTimeout.Timeout = timeout;
                // The handler validates that the breaker samples over at least two attempt timeouts.
                if (resilience.CircuitBreaker.SamplingDuration < 2 * timeout)
                    resilience.CircuitBreaker.SamplingDuration = 2 * timeout;
            });

        services.AddSingleton<ISafeBrowsingService, SafeBrowsingService>();
        return services;
    }
}
