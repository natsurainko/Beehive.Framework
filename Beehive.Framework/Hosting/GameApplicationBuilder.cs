using System.Diagnostics.CodeAnalysis;
using Beehive.Framework.Graphics;
using Beehive.Framework.Hosting.Options;
using Beehive.Framework.Rendering;
using Beehive.Framework.Runtime;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Beehive.Framework.Hosting;

public class GameApplicationBuilder : IHostApplicationBuilder
{
    private readonly HostApplicationBuilder _builder;

    public GameApplicationBuilder(string[]? args = null)
    {
        _builder = new HostApplicationBuilder(args);
        
        Services.AddSingleton<IValidateOptions<GameLoopOptions>, GameLoopOptionsValidator>();

        Services.AddOptions<GameApplicationOptions>();
        Services.AddOptions<WindowSurfaceOptions>();
        Services.AddOptions<GameLoopOptions>().ValidateOnStart();
        
        Services.AddSingleton<GameLoop>();
        Services.AddSingleton<GameDispatcher>();
        
        Services.AddSingleton<RenderPipelineProviderFactory>();
        Services.AddSingleton<GraphicsBackendProviderFactory>();
        Services.AddSingleton<IWindowSurface>(p => 
            p.GetRequiredService<GraphicsBackendProviderFactory>().GetBackendProvider().CreateWindowSurface());
        Services.AddSingleton<IRenderer>(p => 
            p.GetRequiredService<GraphicsBackendProviderFactory>().GetBackendProvider().CreateRenderer());
    }

    public IDictionary<object, object> Properties => (_builder as IHostApplicationBuilder).Properties;
    public IConfigurationManager Configuration => _builder.Configuration;
    public IHostEnvironment Environment => _builder.Environment;
    public ILoggingBuilder Logging => _builder.Logging;
    public IMetricsBuilder Metrics => _builder.Metrics;
    public IServiceCollection Services => _builder.Services;
    
    public void ConfigureContainer<TContainerBuilder>(IServiceProviderFactory<TContainerBuilder> factory, Action<TContainerBuilder>? configure = null)
        where TContainerBuilder : notnull => _builder.ConfigureContainer(factory, configure);

    public GameApplicationBuilder ConfigureWindow<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TWindow>()
        where TWindow : GameWindow
    {
        if (Services.Any(descriptor => descriptor.ServiceType == typeof(GameWindow)))
            throw new InvalidOperationException( "The primary game window has already been configured.");
        
        Services.AddSingleton<GameWindow, TWindow>();
        return this;
    }
    
    public TApplication Build<TApplication>() where TApplication : GameApplication, new()
    {
        TApplication gameApplication = new();
        gameApplication.Host = _builder.Build();
        return gameApplication;
    }
}
