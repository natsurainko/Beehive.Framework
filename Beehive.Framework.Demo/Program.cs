using Beehive.Framework.Demo;
using Beehive.Framework.Demo.Components;
using Beehive.Framework.Demo.Rendering;
using Beehive.Framework.Graphics;
using Beehive.Framework.Hosting;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Silk.NET.Maths;

#if !BEEHIVE_BACKEND_OPENGL
using Beehive.Framework.Direct3D12.Graphics;
using Beehive.Framework.Direct3D12.Hosting;
#else
using Beehive.Framework.OpenGL.Hosting;
#endif

GameApplicationBuilder builder = new();
builder.ConfigureWindow<MainWindow>();
builder.Services.Configure<WindowSurfaceOptions>(o =>
{
    var windowOptions = WindowOptions.Default;
    windowOptions.Size = new Vector2D<int>(800, 600);
    windowOptions.Title = "Beehive Framework Demo";

    o.NativeWindowOptions = windowOptions;
});

builder.AddGameComponent<CameraComponent>();
builder.AddGameComponent<CubeComponent>();

builder.Services.AddSerilog(configure =>
{
    configure
        .MinimumLevel.Debug()
        .WriteTo.Logger(l => 
            l.WriteTo.Console(outputTemplate: "[{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz}][{Level:u3}] <{SourceContext}>: {Message:lj}{NewLine}{Exception}"));
});

#if !BEEHIVE_BACKEND_OPENGL
builder.AddDirect3D12Backend();
builder.AddDirect3D12GeneratedPipeline();

builder.Services.Configure<GameApplicationOptions>(o => o.GraphicsBackend = GraphicsBackend.Direct3D12);
builder.Services.Configure<D3D12GraphicsDeviceOptions>(o => o.EnableDebugLayer = true);
#else
builder.AddOpenGLBackend();
builder.AddOpenGLGeneratedPipeline();

builder.Services.Configure<GameApplicationOptions>(o => o.GraphicsBackend = GraphicsBackend.OpenGL);
#endif

using var application = builder.Build<DemoGameApplication>();
application.Run();
