using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;

namespace Beehive.Framework.Runtime;

/// <summary>
/// Validates <see cref="GameLoopOptions"/> at startup.
/// </summary>
[OptionsValidator]
internal sealed partial class GameLoopOptionsValidator : IValidateOptions<GameLoopOptions>;

/// <summary>
/// Controls how the game loop advances time and schedules fixed updates.
/// </summary>
public sealed class GameLoopOptions
{
    /// <summary>
    /// Gets or sets the number of seconds of game time advanced by each fixed update. Defaults to 1/60 second.
    /// </summary>
    /// <remarks>
    /// The value must be finite and positive. It determines <see cref="FixedUpdateTime.Delta"/>,
    /// not the wall-clock interval between callbacks. A single iteration may run zero or more fixed updates.
    /// </remarks>
    [Range(0.0, double.MaxValue, MinimumIsExclusive = true, ErrorMessage = "FixedTimeStep must be a finite positive number.")]
    public double FixedTimeStep { get; set; } = 1.0 / 60.0;

    /// <summary>
    /// Gets or sets the maximum number of fixed updates per iteration. Must be positive and defaults to 5.
    /// </summary>
    /// <remarks>
    /// Once the loop reaches this limit, it discards any remaining whole steps and carries only the
    /// fractional remainder into the next iteration. This does not affect <see cref="GameUpdateTime.Delta"/>.
    /// </remarks>
    [Range(0u, uint.MaxValue, MinimumIsExclusive = true, ErrorMessage = "MaxFixedUpdatesPerIteration must be greater than 0.")]
    public uint MaxFixedUpdatesPerIteration { get; set; } = 5;

    /// <summary>
    /// Gets or sets the maximum elapsed time, in seconds, counted toward game time per iteration. Defaults to 0.25.
    /// </summary>
    /// <remarks>
    /// The value must be finite and positive. The loop applies this limit before <see cref="TimeScale"/>,
    /// so the scaled delta can exceed it. <see cref="GameUpdateTime.UnscaledDelta"/> and
    /// <see cref="GameUpdateTime.UnscaledTotal"/> always reflect actual elapsed time.
    /// </remarks>
    [Range(0.0, double.MaxValue, MinimumIsExclusive = true, ErrorMessage = "MaxElapsedTime must be a finite positive number.")]
    public double MaxElapsedTime { get; set; } = 0.25;

    /// <summary>
    /// Gets or sets the multiplier applied to elapsed time after clamping. Defaults to 1 (normal speed).
    /// </summary>
    /// <remarks>
    /// The value must be finite and nonnegative. It changes how quickly time accumulates for fixed updates,
    /// not the duration of <see cref="FixedTimeStep"/>. At zero, game time stops and fixed updates pause,
    /// but regular updates still run with a delta of zero.
    /// </remarks>
    [Range(0.0, double.MaxValue, MinimumIsExclusive = false, ErrorMessage = "TimeScale must be a finite, non-negative number.")]
    public double TimeScale { get; set; } = 1.0;
}
