using System.Runtime.CompilerServices;
using SDL3;

namespace Beehive.Framework.Windowing.Sdl;

public static class SdlHelper
{
    public static void ThrowIfFailed(bool value, [CallerArgumentExpression(nameof(value))] string? operation = null)
    {
        if (!value)
            throw new InvalidOperationException($"{operation} failed: {SDL.GetError()}");
    }
}
