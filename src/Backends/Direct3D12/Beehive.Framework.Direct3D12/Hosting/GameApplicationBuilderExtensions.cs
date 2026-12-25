using Beehive.Framework.Direct3D12.Graphics;
using Beehive.Framework.Direct3D12.Windowing;
using Beehive.Framework.Hosting;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Silk.NET.Direct3D12;
using Silk.NET.DXGI;

namespace Beehive.Framework.Direct3D12.Hosting;

public static class GameApplicationBuilderExtensions
{
    public static GameApplicationBuilder<TApp> AddDirect3D12Backend<TApp>(this GameApplicationBuilder<TApp> builder)
        where TApp : GameApplication
    {
        builder.Services.TryAddSingleton(_ => D3D12.GetApi());
        builder.Services.TryAddSingleton(_ => DXGI.GetApi());
        builder.Services.TryAddSingleton<D3D12GraphicsDevice>();
        builder.Services.AddOptions<D3D12GraphicsDeviceOptions>();

        // The API and device are loaded only when D3D12 is selected and the rendering layer is created.
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IWindowFactory, D3D12WindowFactory>(
            services => new D3D12WindowFactory(services.GetRequiredService<D3D12GraphicsDevice>)));
        return builder;
    }
}
