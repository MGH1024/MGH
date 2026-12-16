using System.Reflection;
using MGH.Core.Infrastructure.Persistence.EF.Events;
using MGH.Core.Infrastructure.Persistence.EF.Interceptors;
using Microsoft.Extensions.DependencyInjection;

namespace MGH.Core.Application.Events.EntityLifecycle;

public static class EntityLifecycleRegistration
{
    /// <summary>
    /// Registers MediatR lifecycle handlers and the EF save interceptor.
    /// Add the interceptor to DbContextOptions with AddInterceptors.
    /// </summary>
    public static IServiceCollection AddEntityLifecycleNotifications(
        this IServiceCollection services, Assembly handlerAssembly, params Assembly[] additionalHandlerAssemblies)
    {
        ArgumentNullException.ThrowIfNull(handlerAssembly);
        services.AddMediatR(config => config.RegisterServicesFromAssemblies(
            [handlerAssembly, .. additionalHandlerAssemblies]));

        services.AddScoped<IEntityLifecycleDispatcher, MediatREntityLifecycleDispatcher>();
        services.AddScoped<EntityLifecycleSaveChangesInterceptor>();
        return services;
    }
}
