using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;

namespace Beehive.Framework.Hosting.Options;

/// <summary>
/// 用于 GameLoopOptions 的内部校验器
/// </summary>
[OptionsValidator]
internal sealed partial class GameLoopOptionsValidator : IValidateOptions<GameLoopOptions>;

/// <summary>
/// 游戏循环的配置项
/// </summary>
public sealed class GameLoopOptions
{
    /// <summary>
    /// 每个固定更新步推进的游戏时间，单位为秒，也是传给固定更新的 Delta。
    /// 必须是有限正数，默认值为 1/60 秒。
    /// </summary>
    /// <remarks>
    /// 这不是固定更新回调的实际调用间隔；一次游戏循环迭代可以执行零个或多个固定更新步。
    /// </remarks>
    [Range(0.0, double.MaxValue, MinimumIsExclusive = true, ErrorMessage = "FixedTimeStep must be a finite positive number.")]
    public double FixedTimeStep { get; set; } = 1.0 / 60.0;

    /// <summary>
    /// 单次游戏循环迭代最多执行的固定更新步数。必须大于 0，默认值为 5。
    /// </summary>
    /// <remarks>
    /// 达到上限后，丢弃累积时间中剩余的完整步长，只将不足一个步长的余量留到下次迭代。
    /// 此限制不改变普通更新收到的时间增量。
    /// </remarks>
    [Range(0u, uint.MaxValue, MinimumIsExclusive = true, ErrorMessage = "MaxFixedUpdatesPerIteration must be greater than 0.")]
    public uint MaxFixedUpdatesPerIteration { get; set; } = 5;

    /// <summary>
    /// 单次游戏循环迭代中，计入游戏时间的实际经过时间上限，单位为秒。
    /// 必须是有限正数，默认值为 0.25 秒。
    /// </summary>
    /// <remarks>
    /// 先截断，再应用 <see cref="TimeScale"/>。此上限不影响普通更新收到的
    /// UnscaledDelta 和 UnscaledTotal，也不是缩放后时间增量的上限。
    /// </remarks>
    [Range(0.0, double.MaxValue, MinimumIsExclusive = true, ErrorMessage = "MaxElapsedTime must be a finite positive number.")]
    public double MaxElapsedTime { get; set; } = 0.25;

    /// <summary>
    /// 对截断后的实际经过时间应用的倍率。必须是有限非负数，默认值为 1（不缩放）。
    /// </summary>
    /// <remarks>
    /// 此倍率不改变 <see cref="FixedTimeStep"/>，只改变累积固定更新所需时间的速度。
    /// 为 0 时，游戏时间停止推进，不执行固定更新；普通更新仍会收到 Delta 为 0 的回调。
    /// </remarks>
    [Range(0.0, double.MaxValue, MinimumIsExclusive = false, ErrorMessage = "TimeScale must be a finite, non-negative number.")]
    public double TimeScale { get; set; } = 1.0;
}
