using System.Collections.Immutable;
using Beehive.Framework.Direct3D12.Graphics.Command;
using System.Runtime.InteropServices;
using Beehive.Framework.Direct3D12.Helpers;
using Beehive.Framework.Direct3D12.Windowing;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Silk.NET.Core.Native;
using Silk.NET.Direct3D12;
using Silk.NET.DXGI;
using static Beehive.Framework.Direct3D12.Constants;

namespace Beehive.Framework.Direct3D12.Graphics;

public sealed unsafe partial class D3D12GraphicsDevice : IDisposable
{
    private readonly ILogger<D3D12GraphicsDevice> _logger;

    // ReSharper disable once InconsistentNaming
    private readonly D3D12 _d3d12Api;
    private readonly DXGI _dxgiApi;

    private ComPtr<ID3D12Device10> _device;
    private ComPtr<IDXGIFactory7> _dxgiFactory;

    private ComPtr<ID3D12InfoQueue1> _deviceInfoQueue;
    private uint _deviceInfoQueueMessageFuncCookie;

    private readonly PfnMessageFunc _deviceInfoQueueMessageFunc;
    private readonly D3D12GraphicsDeviceOptions _deviceOptions;

    public ImmutableDictionary<CommandListType, D3D12CommandQueue> DefaultCommandQueues { get; }

    // ReSharper disable once InconsistentNaming
    public D3D12GraphicsDevice(D3D12 d3d12Api, DXGI dxgiApi, IOptions<D3D12GraphicsDeviceOptions> options, ILogger<D3D12GraphicsDevice> logger)
    {
        _d3d12Api = d3d12Api;
        _dxgiApi = dxgiApi;
        _logger = logger;
        _deviceOptions = options.Value;
        _deviceInfoQueueMessageFunc = PfnMessageFunc.From(MessageFunc);
        
        uint dxgiFactoryFlags = 0;
        if (_deviceOptions.EnableDebugLayer) EnableDebugLayer(ref dxgiFactoryFlags);
        SilkMarshal.ThrowHResult(_dxgiApi.CreateDXGIFactory2(dxgiFactoryFlags, out _dxgiFactory));
        
        ComPtr<IDXGIAdapter1> adapter = default;
        try
        {
            SilkMarshal.ThrowHResult(EnumerateAdapters(out adapter));
            SilkMarshal.ThrowHResult(CreateDevice(in adapter));
            LogAdapterInfo(in adapter);
            LogDeviceCreated();
        }
        finally
        {
            adapter.Dispose();
        }
        
        CommandListType[] types = [CommandListType.Direct, CommandListType.Compute, CommandListType.Copy];
        DefaultCommandQueues = types.ToImmutableDictionary(
            t => t, 
            t => CreateCommandQueue(new CommandQueueDesc(t))
        );
    }

    private int EnumerateAdapters(out ComPtr<IDXGIAdapter1> refAdapter)
    {
        ComPtr<IDXGIAdapter1> adapter = default;
        uint adapterIndex = 0;
        
        bool Enumerator() => HResult.IndicatesSuccess(_dxgiFactory.EnumAdapterByGpuPreference
        (
            adapterIndex++,
            GpuPreference.HighPerformance,
            out adapter
        ));
        
        try
        {
            if (_deviceOptions.ForceSoftwareAdapter)
            {
                while (Enumerator())
                {
                    var dxgiAdapterDesc = new AdapterDesc1();
                    var hresult = adapter.GetDesc1(ref dxgiAdapterDesc);
                    if (HResult.IndicatesError(hresult)) return hresult;
                    if ((dxgiAdapterDesc.Flags & (uint)AdapterFlag.Software) > 0) break;
                }

                return S_OK;
            }

            while (Enumerator())
            {
                var dxgiAdapterDesc = new AdapterDesc1();
                var hresult = adapter.GetDesc1(ref dxgiAdapterDesc);
                if (HResult.IndicatesError(hresult)) return hresult;
                if ((dxgiAdapterDesc.Flags & (uint)AdapterFlag.Software) > 0) continue;

                return S_OK;
            }

            return E_FAIL;
        }
        finally
        {
            refAdapter = adapter;
        }
    }

    private int CreateDevice(in ComPtr<IDXGIAdapter1> adapter)
    {
        Span<D3DFeatureLevel> d3D12FeatureLevels =
        [
            D3DFeatureLevel.Level122,
            D3DFeatureLevel.Level121,
            D3DFeatureLevel.Level120
        ];

        foreach (var featureLevel in d3D12FeatureLevels)
        {
            if (featureLevel < _deviceOptions.MinimumFeatureLevel) break;
            if (!HResult.IndicatesSuccess(_d3d12Api.CreateDevice(adapter, featureLevel, out _device))) continue;
            if (_deviceOptions.EnableDebugLayer)
            {
                #region QueryInterface();
                SilkMarshal.ThrowHResult(_device.QueryInterface(out _deviceInfoQueue));
                _deviceInfoQueue.RegisterMessageCallback
                (
                    _deviceInfoQueueMessageFunc,
                    MessageCallbackFlags.FlagNone,
                    null,
                    ref _deviceInfoQueueMessageFuncCookie
                );
                #endregion
            }
            
            return S_OK;
        }

        return E_FAIL;
    }

    private void LogAdapterInfo(in ComPtr<IDXGIAdapter1> adapter)
    {
        if (!_logger.IsEnabled(LogLevel.Information)) return;

        AdapterDesc1 description = default;
        var result = adapter.GetDesc1(ref description);
        if (HResult.IndicatesError(result))
        {
            LogAdapterInfoFailed(result);
            return;
        }

        var name = new ReadOnlySpan<char>(description.Description, 128);
        var terminator = name.IndexOf('\0');
        if (terminator >= 0) name = name[..terminator];

        LogAdapterSelected(name.ToString(), description.DedicatedVideoMemory / BytesPerMiB);
    }

    private void EnableDebugLayer(ref uint dxgiFactoryFlags)
    {
        dxgiFactoryFlags |= DXGI.CreateFactoryDebug;
        
        SilkMarshal.ThrowHResult(_d3d12Api.GetDebugInterface(out ComPtr<ID3D12Debug5> debug));
        debug.EnableDebugLayer();
        debug.Dispose();
        
        SilkMarshal.ThrowHResult(_dxgiApi.GetDebugInterface1(0, out ComPtr<IDXGIDebug1> dxgiDebug));
        dxgiDebug.EnableLeakTrackingForThread();
        dxgiDebug.Dispose();
        
        LogDebugLayerEnabled();
    }

    public ID3D12Device10* GetDevice() => _device.Handle;
    
    public D3D12 GetD3D12Api() => _d3d12Api;
    
    public DXGI GetDXGIApi() => _dxgiApi;
    
    public void Dispose()
    {
        foreach (var commandQueue in DefaultCommandQueues.Values)
        {
            commandQueue.Flush();
            commandQueue.Dispose();
        }
        
        _device.Dispose();
        _device = default;
        _dxgiFactory.Dispose();
        _dxgiFactory = default;

        if (_deviceOptions.EnableDebugLayer)
        {
            // Report after releasing device references, using an independently owned debug interface.
            SilkMarshal.ThrowHResult(_dxgiApi.GetDebugInterface1(0, out ComPtr<IDXGIDebug1> dxgiDebug));
            try
            {
                LogReportDXGILiveObjects();
                SilkMarshal.ThrowHResult(dxgiDebug.ReportLiveObjects(
                    DXGI_DEBUG_ALL, DebugRloFlags.Detail | DebugRloFlags.IgnoreInternal));
            }
            finally
            {
                dxgiDebug.Dispose();
            }
            
            _deviceInfoQueue.UnregisterMessageCallback(_deviceInfoQueueMessageFuncCookie);
            _deviceInfoQueue.Dispose();
            _deviceInfoQueue = default;
        }
        
        LogDeviceDisposed();
    }
    
    private void MessageFunc(MessageCategory category, MessageSeverity severity, MessageID id, byte* pDescription, void* _)
    {
        string? pDescriptionRaw = Marshal.PtrToStringAnsi((IntPtr)pDescription);
        LogInfoQueue
        (
            D3D12DebugMessageNames.GetName(category),
            D3D12DebugMessageNames.GetName(severity),
            D3D12DebugMessageNames.GetName(id),
            string.IsNullOrEmpty(pDescriptionRaw) ? "(empty native message)" : pDescriptionRaw
        );
    }
}

public partial class D3D12GraphicsDevice
{
    public unsafe D3D12CommandQueue CreateCommandQueue(in CommandQueueDesc desc) => new((ID3D12Device*)_device.Handle, in desc);
    
    public unsafe D3D12CommandAllocator CreateCommandAllocator(CommandListType commandListType) => new((ID3D12Device*)_device.Handle, commandListType);
    
    public unsafe D3D12CommandList CreateCommandList(CommandListType commandListType) => new((ID3D12Device5*)_device.Handle, commandListType);
    
    public unsafe DXGISwapChain CreateSwapChain(D3D12CommandQueue commandQueue, NativeWindow window, in SwapChainDesc1 desc)
    {
        if ((desc.Flags & (uint)SwapChainFlag.AllowTearing) != 0)
        {
            Silk.NET.Core.Bool32 supported = default;
            SilkMarshal.ThrowHResult(_dxgiFactory.CheckFeatureSupport(
                Silk.NET.DXGI.Feature.PresentAllowTearing, &supported, (uint)sizeof(Silk.NET.Core.Bool32)));
            if (!supported) throw new NotSupportedException("This system does not support swap-chain tearing.");
        }
        
        return new DXGISwapChain(commandQueue, _dxgiFactory, window, desc);
    }
}

public partial class D3D12GraphicsDevice
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to forward {Api} debug messages")]
    private partial void LogDebugForwardingFailed(string api, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "D3D12 Debug Layer Enabled")]
    private partial void LogDebugLayerEnabled();
    
    [LoggerMessage(Level = LogLevel.Information, Message = "DXGI Live Objects")]
    // ReSharper disable once InconsistentNaming
    private partial void LogReportDXGILiveObjects();
    
    [LoggerMessage(Level = LogLevel.Information, Message = "D3D12 Device Created")]
    private partial void LogDeviceCreated();
    
    [LoggerMessage(Level = LogLevel.Information, Message = "D3D12 Device Disposed")]
    private partial void LogDeviceDisposed();

    [LoggerMessage(Level = LogLevel.Information, Message = "D3D12 Adapter: {Name}; DedicatedVideoMemory={DedicatedVideoMemoryMiB:F0} MiB")]
    private partial void LogAdapterSelected(string name, double dedicatedVideoMemoryMiB);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to query D3D12 adapter information: HRESULT=0x{HResult:X8}")]
    private partial void LogAdapterInfoFailed(int hResult);
    
    [LoggerMessage(Level = LogLevel.Debug, Message = "[{Category}] [{Severity}] [{MessageId}]: {Description}")]
    private partial void LogInfoQueue(string category, string severity, string messageId, string description);
}
