using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Smaoin.Shared.BusinessVerification;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IBusinessVerificationService"/> (Companies House + HMRC VAT).
    /// Configuration section: <c>"BusinessVerification"</c> — see <see cref="BusinessVerificationOptions"/>.
    /// Credentials are optional per verifier; an unconfigured verifier returns
    /// <see cref="VerificationOutcome.Unavailable"/> rather than throwing.
    /// </summary>
    public static IServiceCollection AddSmaoinBusinessVerification(this IServiceCollection services)
    {
        services.AddOptions<BusinessVerificationOptions>()
            .BindConfiguration(BusinessVerificationOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);

        services.AddHttpClient(BusinessVerificationHttpClients.CompaniesHouse, (sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<BusinessVerificationOptions>>().Value;
            client.BaseAddress = new Uri(options.CompaniesHouseBaseUrl);
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Smaoin-BusinessVerification/1.0");
        });

        services.AddHttpClient(BusinessVerificationHttpClients.HmrcVat, (sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<BusinessVerificationOptions>>().Value;
            client.BaseAddress = new Uri(options.HmrcBaseUrl);
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
        });

        services.AddSingleton<ICompaniesHouseClient, CompaniesHouseClient>();
        services.AddSingleton<IHmrcVatClient, HmrcVatClient>();
        services.AddSingleton<IBusinessVerificationService, BusinessVerificationService>();

        return services;
    }
}
