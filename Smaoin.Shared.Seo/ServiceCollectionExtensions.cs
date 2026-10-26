using Microsoft.Extensions.DependencyInjection;
using Smaoin.Shared.Seo.JsonLd;
using Smaoin.Shared.Seo.Sitemap;

namespace Smaoin.Shared.Seo;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSmaoinSeo(this IServiceCollection services)
    {
        services.AddOptions<SeoSettings>()
            .BindConfiguration(SeoSettings.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        // The meta builder reads the current request (canonical path + noindex query params), so the
        // package registers the accessor itself — AddHttpContextAccessor is idempotent, so a host that
        // already added it is unaffected.
        services.AddHttpContextAccessor();
        services.AddSingleton<ISeoMetaBuilder, SeoMetaBuilder>();
        services.AddSingleton<IJsonLdSerializer, JsonLdSerializer>();
        services.AddSingleton<ISeoJsonLd, SeoJsonLd>();
        services.AddSingleton<ISeoWorksJsonLd, SeoWorksJsonLd>();
        services.AddSingleton<ISitemapBuilder, SitemapBuilder>();
        return services;
    }
}
