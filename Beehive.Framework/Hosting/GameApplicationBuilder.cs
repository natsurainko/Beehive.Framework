using System.Diagnostics.CodeAnalysis;
using Beehive.Framework.Runtime;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.Metrics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using GameLoopOptionsValidator = Beehive.Framework.Runtime.GameLoopOptionsValidator;

namespace Beehive.Framework.Hosting;

public class GameApplicationBuilder : IHostApplicationBuilder
{
    private readonly HostApplicationBuilder _builder;

    public GameApplicationBuilder(string[]? args = null)
    {
        _builder = new HostApplicationBuilder(args);
        
        Services.AddOptions<GameApplicationOptions>();
        Services.AddOptions<GameWindowOptions>();
        Services.AddSingleton<BackendProviderResolver>();

        Services.AddSingleton<IValidateOptions<GameLoopOptions>, GameLoopOptionsValidator>();
        Services.AddOptions<GameLoopOptions>().ValidateOnStart();
        Services.AddSingleton<GameLoop>();
        Services.AddSingleton<GameDispatcher>();
    }

    public IDictionary<object, object> Properties => (_builder as IHostApplicationBuilder).Properties;
    public IConfigurationManager Configuration => _builder.Configuration;
    public IHostEnvironment Environment => _builder.Environment;
    public ILoggingBuilder Logging => _builder.Logging;
    public IMetricsBuilder Metrics => _builder.Metrics;
    public IServiceCollection Services => _builder.Services;
    
    public void ConfigureContainer<TContainerBuilder>(IServiceProviderFactory<TContainerBuilder> factory, Action<TContainerBuilder>? configure = null)
        where TContainerBuilder : notnull => _builder.ConfigureContainer(factory, configure);

    /// <summary>
    /// Registers a component for regular updates using the same singleton available through its concrete type.
    /// </summary>
    public GameApplicationBuilder AddGameUpdateComponent<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TComponent>()
        where TComponent : class, IGameUpdate
    {
        Services.TryAddSingleton<TComponent>();
        Services.TryAddEnumerable(ServiceDescriptor.Singleton<IGameUpdate, TComponent>(p => p.GetRequiredService<TComponent>()));
        return this;
    }

    /// <summary>
    /// Registers a component for fixed updates, reusing its singleton if it also receives regular updates.
    /// </summary>
    public GameApplicationBuilder AddFixedUpdateComponent<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TComponent>()
        where TComponent : class, IFixedUpdate
    {
        Services.TryAddSingleton<TComponent>();
        Services.TryAddEnumerable(ServiceDescriptor.Singleton<IFixedUpdate, TComponent>(p => p.GetRequiredService<TComponent>()));
        return this;
    }

    /// <summary>
    /// Registers the primary window as a singleton accessible by its concrete type and as <see cref="GameWindow"/>.
    /// </summary>
    public GameApplicationBuilder ConfigureWindow<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TWindow>()
        where TWindow : GameWindow
    {
        if (Services.Any(descriptor => descriptor.ServiceType == typeof(GameWindow)))
            throw new InvalidOperationException("The primary game window has already been configured.");
        
        Services.AddSingleton<TWindow>();
        Services.AddSingleton<GameWindow, TWindow>(p => p.GetRequiredService<TWindow>());
        return this;
    }
    
    /// <summary>
    /// Builds the application and its host without starting the game loop.
    /// </summary>
    public TApplication Build<TApplication>() where TApplication : GameApplication, new()
    {
        TApplication gameApplication = new();
        gameApplication.Host = _builder.Build();
        return gameApplication;
    }
}
