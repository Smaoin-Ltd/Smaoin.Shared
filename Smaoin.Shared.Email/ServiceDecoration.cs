using Microsoft.Extensions.DependencyInjection;

namespace Smaoin.Shared.Email;

/// <summary>Putting a wrapper in front of a service that is already registered: the mail gate, and the journeys' captures.</summary>
public static class ServiceDecoration
{
    /// <summary>
    /// Puts <paramref name="decorate"/>'s wrapper in front of the <typeparamref name="TService"/> already registered, built
    /// the way its registration said (type, factory or instance), with the same lifetime.
    /// </summary>
    /// <exception cref="InvalidOperationException">Nothing (unkeyed) is registered for <typeparamref name="TService"/> yet.</exception>
    public static IServiceCollection DecorateService<TService>(this IServiceCollection services, Func<IServiceProvider, TService, TService> decorate)
        where TService : class
    {
        var registered = services.LastOrDefault(d => d.ServiceType == typeof(TService) && !d.IsKeyedService)
                         ?? throw new InvalidOperationException($"{typeof(TService).Name} must be registered before a wrapper can be put in front of it.");
        services.Remove(registered);
        services.Add(new ServiceDescriptor(typeof(TService), sp => decorate(sp, Build<TService>(sp, registered)), registered.Lifetime));
        return services;
    }

    private static TService Build<TService>(IServiceProvider sp, ServiceDescriptor registered) where TService : class => registered switch
    {
        { ImplementationInstance: TService instance } => instance,
        { ImplementationFactory: { } factory }        => (TService)factory(sp),
        { ImplementationType: { } type }              => (TService)ActivatorUtilities.CreateInstance(sp, type),
        _ => throw new InvalidOperationException($"The registered {typeof(TService).Name} cannot be wrapped."),
    };
}
