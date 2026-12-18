namespace Beehive.Framework.Windowing;

/// <summary>
/// 窗口呈现层的配置项
/// </summary>
public sealed class WindowSurfaceOptions
{
    /// <summary>
    /// 垂直同步，默认值为 True 。
    /// </summary>
    public bool VSync { get; set; } = true;
    
    /// <summary>
    /// 
    /// </summary>
    public WindowOptions NativeWindowOptions { get; set; } = WindowOptions.Default;
}
