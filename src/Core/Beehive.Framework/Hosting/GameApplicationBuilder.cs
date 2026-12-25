using System.Diagnostics.CodeAnalysis;
using Beehive.Framework.Runtime;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Beehive.Framework.Hosting;

// We don't use IHostApplicationBuilder to implement this type,
// because GameApplication really isn't a good fit for the IHost start/stop/run model:
// GameApplication strictly requires running its main loop blocking on the main thread, especially on macOS.
// And IHost just never quite fits that requirement,
// so we went with a ServiceCollection implementation instead and implemented our own GameApplication.Run method.

public class GameApplicationBuilder<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TApplication> 
    where TApplication : GameApplication
{
    public ServiceCollection Services { get; } = new();
    
    public GameApplicationBuilder()
    {
        // Construct TApplication through DI, so user-side code can use constructor dependency injection
        Services.AddSingleton<TApplication>();
        
        Services.AddOptions<GameApplicationOptions>();
        Services.AddSingleton<BackendProviderResolver>();

        Services.AddSingleton<IValidateOptions<GameLoopOptions>, GameLoopOptionsValidator>();
        Services.AddOptions<GameLoopOptions>().ValidateOnStart();
        Services.AddSingleton<GameLoop>();
        Services.AddSingleton<GameDispatcher>();
        
        Services.AddLogging(builder => builder.AddConsole());
    }

    public TApplication Build()
    {
        ServiceProvider provider = Services.BuildServiceProvider();
        TApplication app = provider.GetRequiredService<TApplication>();
        app._internalServices = provider;
        return app;
    }

    public GameApplicationBuilder<TApplication> ConfigureWindow<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TWindow>()
        where TWindow : GameWindow
    {
        if (Services.Any(d => d.ServiceType == typeof(GameWindow)))
            throw new InvalidOperationException("The primary game window has already been configured.");
        
        Services.AddSingleton<TWindow>();
        Services.AddSingleton<GameWindow, TWindow>(p => p.GetRequiredService<TWindow>());
        return this;
    }

    public GameApplicationBuilder<TApplication> AddGameUpdateComponent<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TComponent>()
        where TComponent : class, IGameUpdate
    {
        Services.TryAddSingleton<TComponent>();
        Services.TryAddEnumerable(ServiceDescriptor.Singleton<IGameUpdate, TComponent>(p => p.GetRequiredService<TComponent>()));
        return this;
    }

    public GameApplicationBuilder<TApplication> AddFixedUpdateComponent<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TComponent>()
        where TComponent : class, IFixedUpdate
    {
        Services.TryAddSingleton<TComponent>();
        Services.TryAddEnumerable(ServiceDescriptor.Singleton<IFixedUpdate, TComponent>(p => p.GetRequiredService<TComponent>()));
        return this;
    }
}
