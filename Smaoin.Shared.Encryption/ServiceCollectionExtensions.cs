using Microsoft.Extensions.DependencyInjection;

namespace Smaoin.Shared.Encryption;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSmaoinEncryption(this IServiceCollection services)
    {
        services.AddOptions<EncryptionOptions>()
            .BindConfiguration(EncryptionOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IEncryptionService, AesEncryptionService>();
        return services;
    }

    /// <summary>
    /// Registers <see cref="IHmacService"/> bound from the <c>Hmac</c> config section.
    /// The key must be at least 32 characters and stored in Key Vault / user secrets.
    /// </summary>
    public static IServiceCollection AddSmaoinHmac(this IServiceCollection services)
    {
        services.AddOptions<HmacOptions>()
            .BindConfiguration(HmacOptions.SectionName);
        services.AddSingleton<IHmacService, HmacService>();
        return services;
    }
}
