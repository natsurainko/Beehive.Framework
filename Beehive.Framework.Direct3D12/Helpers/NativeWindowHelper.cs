using Beehive.Framework.Windowing;
using SDL3;

namespace Beehive.Framework.Direct3D12.Helpers;

public static class NativeWindowHelper
{
    public static IntPtr GetWindowHandle(this NativeWindow nativeWindow)
    {
        uint properties = SDL.GetWindowProperties(nativeWindow.SdlHandle);
        IntPtr hwnd = SDL.GetPointerProperty(properties, "SDL.window.win32.hwnd", 0);
        return hwnd;
    }
}
