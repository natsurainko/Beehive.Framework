using System.Diagnostics.CodeAnalysis;
using Beehive.Framework.Graphics;
using Beehive.Framework.Rendering;
using Beehive.Framework.Runtime;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Silk.NET.Windowing;

namespace Beehive.Framework.Hosting;

public class GameApplicationBuilder : IHostApplicationBuilder
{
    private readonly HostApplicationBuilder _builder;

    public GameApplicationBuilder(GameApplicationOptions applicationOptions, string[]? args = null)
    {
        _builder = new HostApplicationBuilder(args);

        Services.AddSingleton(applicationOptions);
        Services.AddSingleton<GraphicsBackendProviderFactory>();
        Services.AddSingleton<RenderPipelineProviderFactory>();
        
        Services.AddSingleton<GameDispatcher>();
        Services.AddSingleton<GameLoop>();
    }

    public IDictionary<object, object> Properties => (_builder as IHostApplicationBuilder).Properties;
    public IConfigurationManager Configuration => _builder.Configuration;
    public IHostEnvironment Environment => _builder.Environment;
    public ILoggingBuilder Logging => _builder.Logging;
    public IMetricsBuilder Metrics => _builder.Metrics;
    public IServiceCollection Services => _builder.Services;
    
    public void ConfigureContainer<TContainerBuilder>(IServiceProviderFactory<TContainerBuilder> factory, Action<TContainerBuilder>? configure = null)
        where TContainerBuilder : notnull => _builder.ConfigureContainer(factory, configure);

    public GameApplicationBuilder ConfigureWindow<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TWindow>(
        WindowOptions windowOptions) where TWindow : GameWindow
    {
        if (Services.Any(descriptor => descriptor.ServiceType == typeof(GameWindow)))
            throw new InvalidOperationException( "The primary game window has already been configured.");
        
        Services.AddSingleton<GameWindow>(p =>
        {
            var coreWindow = CoreWindowFactory.CreateCoreWindow
            (
                p.GetRequiredService<GraphicsBackendProviderFactory>().GetBackendProvider(),
                windowOptions,
                p.GetRequiredService<ILogger<IWindow>>()
            );
            
            try
            {
                return ActivatorUtilities.CreateInstance<TWindow>(p, coreWindow);
            }
            catch
            {
                coreWindow.Dispose();
                throw;
            }
        });
        
        return this;
    }
    
    public TApplication Build<TApplication>() where TApplication : GameApplication, new()
    {
        Services.AddSingleton<IRenderer>(p => RendererFactory.CreateRenderer
        (
            p.GetRequiredService<GraphicsBackendProviderFactory>().GetBackendProvider(),
            p.GetRequiredService<ILogger<IRenderer>>()
        ));
        
        Services.AddSingleton<IGraphicsSurface>(p => GraphicsSurfaceFactory.CreateGraphicsSurface
        (
            p.GetRequiredService<GraphicsBackendProviderFactory>().GetBackendProvider(),
            p.GetRequiredService<ILogger<IGraphicsSurface>>()
        ));
        
        TApplication gameApplication = new();
        gameApplication.Host = _builder.Build();
        return gameApplication;
    }
}
