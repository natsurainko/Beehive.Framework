using Beehive.Framework.Graphics;

namespace Beehive.Framework.Hosting.Options;

/// <summary>
/// 游戏应用的配置项
/// </summary>
public sealed class GameApplicationOptions
{
    /// <summary>
    /// 目标的图形后端，默认值为 <see cref="GraphicsBackend.None"/> 。
    /// </summary>
    /// <remarks>
    /// 调用方应该总是显示指定此项。
    /// </remarks>
    public GraphicsBackend GraphicsBackend { get; set; } = GraphicsBackend.None;
}
