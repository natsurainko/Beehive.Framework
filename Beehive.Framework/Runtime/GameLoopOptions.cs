namespace Beehive.Framework.Runtime;

public class GameLoopOptions
{
    public double FixedTimeStep  { get; set; } = 1.0 / 60.0;

    public uint MaxFixedUpdatesPerIteration { get; set; } = 5;

    public double MaxElapsedTime { get; set; } = 0.25;
    
    public double TimeScale { get; set; } = 1.0;
}
