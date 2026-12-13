using Beehive.Framework.Demo;
using Beehive.Framework.Demo.Rendering;
using Beehive.Framework.Graphics;
using Beehive.Framework.Hosting;
using Beehive.Framework.Hosting.Options;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Silk.NET.Maths;
using Silk.NET.Windowing;

#if BEEHIVE_BACKEND_METAL
using Beehive.Framework.Metal.Hosting;
#elif BEEHIVE_BACKEND_OPENGL
using Beehive.Framework.OpenGL.Hosting;
#else
using Beehive.Framework.Direct3D12.Graphics;
using Beehive.Framework.Direct3D12.Hosting;
#endif

GameApplicationBuilder builder = new();
builder.ConfigureWindow<MainWindow>();
builder.Services.Configure<WindowSurfaceOptions>(o =>
{
    var windowOptions = WindowOptions.Default;
    windowOptions.IsVisible = true;
    windowOptions.Size = new Vector2D<int>(800, 600);
    windowOptions.Title = "Beehive Framework Demo";

    o.NativeWindowOptions = windowOptions;
});

builder.Services.AddSerilog(configure =>
{
    configure
        .MinimumLevel.Debug()
        .WriteTo.Logger(l => 
            l.WriteTo.Console(outputTemplate: "[{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz}][{Level:u3}] <{SourceContext}>: {Message:lj}{NewLine}{Exception}"));
});

#if BEEHIVE_BACKEND_METAL
builder.Services.Configure<GameApplicationOptions>(o => o.GraphicsBackend = GraphicsBackend.Metal);
builder.AddMetalBackend();
builder.AddMetalGeneratedPipeline();
#elif BEEHIVE_BACKEND_OPENGL
builder.Services.Configure<GameApplicationOptions>(o => o.GraphicsBackend = GraphicsBackend.OpenGL);
builder.AddOpenGLBackend();
builder.AddOpenGLGeneratedPipeline();
#else
builder.Services.Configure<GameApplicationOptions>(o => o.GraphicsBackend = GraphicsBackend.Direct3D12);
builder.Services.Configure<D3D12GraphicsDeviceOptions>(o => o.EnableDebugLayer = true);
builder.AddDirect3D12Backend();
builder.AddDirect3D12GeneratedPipeline();
#endif

using var application = builder.Build<DemoGameApplication>();
application.Run();