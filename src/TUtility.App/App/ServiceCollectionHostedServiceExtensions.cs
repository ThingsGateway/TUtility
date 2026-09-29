

using Microsoft.Extensions.Hosting;

using System.Diagnostics.CodeAnalysis;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for adding hosted services to an <see cref="IServiceCollection" />.
/// </summary>
public static class ServiceCollectionHostedServiceExtensions
{

    /// <summary>
    /// Add an <see cref="IHostedService"/> registration for the given type.
    /// </summary>
    public static IServiceCollection AddHostedService<TService, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THostedService>(this IServiceCollection services)
    where TService : class
    where THostedService : class, IHostedService, TService
    {

        services.AddSingleton<THostedService>();
        services.AddHostedService<THostedService>(provider => provider.GetService<THostedService>());
        services.AddSingleton<TService>(provider => provider.GetService<THostedService>());

        return services;
    }
}
