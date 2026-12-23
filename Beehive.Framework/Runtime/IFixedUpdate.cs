namespace Beehive.Framework.Runtime;

public readonly record struct FixedUpdateTime
(
    double Delta, 
    double Total, 
    ulong Ticks
);

public interface IFixedUpdate
{
    void FixedUpdate(in FixedUpdateTime fixedUpdateTime);
}
