using Beehive.Framework.Demo;
using Beehive.Framework.Demo.Rendering;
using Beehive.Framework.Graphics;
using Beehive.Framework.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Silk.NET.Maths;
using Silk.NET.Windowing;

#if BEEHIVE_BACKEND_OPENGL
using Beehive.Framework.OpenGL.Hosting;
#else
using Beehive.Framework.Direct3D12.Graphics;
using Beehive.Framework.Direct3D12.Hosting;
#endif

// Native AOT trims the automatic window-platform discovery, so register the
// SDL backend explicitly before creating the window.
SdlPlatformRegistration.Register();

#if !BEEHIVE_BACKEND_OPENGL
var builder = new GameApplicationBuilder(new GameApplicationOptions(GraphicsBackend.Direct3D12))
    .AddDirect3D12Backend()
    .AddDirect3D12GeneratedPipeline();

builder.Services.Configure<D3D12GraphicsDeviceOptions>(o => o.EnableDebugLayer = true);
#else
var builder = new GameApplicationBuilder(new GameApplicationOptions(GraphicsBackend.OpenGL))
    .AddOpenGLBackend()
    .AddOpenGLGeneratedPipeline();
#endif

var windowOptions = WindowOptions.Default;
windowOptions.IsVisible = true;
windowOptions.Size = new Vector2D<int>(800, 600);
windowOptions.Title = "Beehive Framework Demo";

builder.ConfigureWindow<MainWindow>(windowOptions);
builder.Services.AddSerilog(configure =>
{
    configure
        .MinimumLevel.Debug()
        .WriteTo.Logger(l => 
            l.WriteTo.Console(outputTemplate: "[{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz}][{Level:u3}] <{SourceContext}>: {Message:lj}{NewLine}{Exception}"));
});

using var application = builder.Build<DemoGameApplication>();
application.Run();
