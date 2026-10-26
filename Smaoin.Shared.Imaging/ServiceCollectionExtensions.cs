using Microsoft.Extensions.DependencyInjection;

namespace Smaoin.Shared.Imaging;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSmaoinImageResizer(this IServiceCollection services)
    {
        services.AddOptions<ImageResizerOptions>()
            .BindConfiguration(ImageResizerOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IImageResizer, ImageResizer>();
        return services;
    }
}
