namespace Beehive.Framework.Runtime;

public readonly record struct GameUpdateTime
(
    double Delta,
    double Total,
    double UnscaledDelta,
    double UnscaledTotal,
    ulong Ticks
);
