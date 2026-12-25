using Beehive.Framework.Demo;
using Beehive.Framework.Demo.Components;
using Beehive.Framework.Demo.Rendering;
using Beehive.Framework.Graphics;
using Beehive.Framework.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Silk.NET.Maths;

#if BEEHIVE_BACKEND_METAL
using Beehive.Framework.Metal.Hosting;
#elif BEEHIVE_BACKEND_OPENGL
using Beehive.Framework.OpenGL.Hosting;
#else
using Beehive.Framework.Direct3D12.Graphics;
using Beehive.Framework.Direct3D12.Hosting;
#endif

GameApplicationBuilder<DemoGameApplication> builder = new();
builder.ConfigureWindow<MainWindow>();
builder.Services.Configure<GameApplicationOptions>(o =>
{
    o.GameWindowOptions = o.GameWindowOptions with
    {
        Size = new Vector2D<int>(800, 600),
        Title = "Beehive Framework Demo"
    };
});

builder.AddGameUpdateComponent<CameraComponent>();
builder.AddGameUpdateComponent<CubeComponent>();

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

builder
    .Build()
    .Run();
