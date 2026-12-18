using SDL3;

namespace Beehive.Framework.Helpers;

public static class SdlHelper
{
    public static void ThrowIfFailed(bool value)
    {
        if (!value)
            throw new Exception(SDL.GetError());
    }
}
