using Beehive.Framework.Windowing;
using Silk.NET.Windowing;

namespace Beehive.Framework.Demo;

public class MainWindow(IWindow window) : GameWindow(window)
{
    protected override void OnLoad()
    {
        Center();
    }
}
