using System.Diagnostics;

namespace Beehive.Framework.Runtime;

public readonly record struct ClockSample(double Elapsed, double Total);

public class GameTimer
{
    private long _startTimestamp;
    private long _previousTimestamp;
    
    internal void Reset()
    {
        var timestamp = Stopwatch.GetTimestamp();
        _startTimestamp = timestamp;
        _previousTimestamp = timestamp;
    }

    internal ClockSample Sample()
    {
        var timestamp = Stopwatch.GetTimestamp();
        var elapsed = Stopwatch.GetElapsedTime(_previousTimestamp, timestamp).TotalSeconds;
        var total = Stopwatch.GetElapsedTime(_startTimestamp, timestamp).TotalSeconds;
        _previousTimestamp = timestamp;
        
        return new ClockSample(elapsed, total);
    }
}
