using Beehive.Framework.Direct3D12.Graphics;
using Beehive.Framework.Graphics;
using Beehive.Framework.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Silk.NET.Direct3D12;
using Silk.NET.DXGI;

namespace Beehive.Framework.Direct3D12.Hosting;

public static class GameApplicationBuilderExtensions
{
    public static GameApplicationBuilder AddDirect3D12Backend(this GameApplicationBuilder builder)
    {
        builder.Services.AddSingleton(D3D12.GetApi());
        builder.Services.AddSingleton(DXGI.GetApi());
        builder.Services.AddSingleton<D3D12GraphicsDevice>();
        builder.Services.AddOptions<D3D12GraphicsDeviceOptions>();
        builder.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IGraphicsBackendProvider, D3D12BackendProvider>());
        return builder;
    }
}
