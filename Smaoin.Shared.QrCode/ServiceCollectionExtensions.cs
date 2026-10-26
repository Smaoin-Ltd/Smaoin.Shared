using Microsoft.Extensions.DependencyInjection;

namespace Smaoin.Shared.QrCode;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSmaoinQrCode(this IServiceCollection services)
    {
        services.AddSingleton<IQrCodeGenerator, QrCodeGenerator>();
        return services;
    }
}
