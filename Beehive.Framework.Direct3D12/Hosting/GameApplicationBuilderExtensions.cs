using Beehive.Framework.Direct3D12.Graphics;
using Beehive.Framework.Direct3D12.Windowing;
using Beehive.Framework.Hosting;
using Beehive.Framework.Windowing.Sdl;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Silk.NET.Direct3D12;
using Silk.NET.DXGI;

namespace Beehive.Framework.Direct3D12.Hosting;

public static class GameApplicationBuilderExtensions
{
    public static GameApplicationBuilder AddDirect3D12Backend(this GameApplicationBuilder builder)
    {
        builder.Services.TryAddSingleton(_ => D3D12.GetApi());
        builder.Services.TryAddSingleton(_ => DXGI.GetApi());
        builder.Services.TryAddSingleton<D3D12GraphicsDevice>();
        builder.Services.AddOptions<D3D12GraphicsDeviceOptions>();

        // 仅当选中 D3D12 并创建呈现层时才加载 API 和设备。
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<ISdlWindowSurfaceFactory, D3D12WindowSurfaceFactory>(
            services => new D3D12WindowSurfaceFactory(services.GetRequiredService<D3D12GraphicsDevice>)));
        return builder;
    }
}
