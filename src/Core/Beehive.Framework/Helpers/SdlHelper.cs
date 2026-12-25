using System.Runtime.CompilerServices;
using SDL3;

namespace Beehive.Framework.Helpers;

public static class SdlHelper
{
    public static void ThrowIfFailed(bool result, [CallerArgumentExpression(nameof(result))] string? operation = null)
    {
        if (!result)
        {
            throw new InvalidOperationException($"{operation} failed: {SDL.GetError()}");
        }
    }
}
