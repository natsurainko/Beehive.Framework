using Metal.NET;

namespace Beehive.Framework.Metal.Rendering.Buffers;

internal static class MetalBufferStorage
{
    public static unsafe MTLBuffer Copy<T>(MTLDevice device, ReadOnlySpan<T> data) where T : unmanaged
    {
        ArgumentOutOfRangeException.ThrowIfZero(data.Length);
        nuint byteCount = checked((nuint)data.Length * (nuint)sizeof(T));
        fixed (T* pointer = data)
        {
            var buffer = device.MakeBuffer((nint)pointer, byteCount, MTLResourceOptions.StorageModeShared);
            if (buffer.IsNull)
                throw new InvalidOperationException($"Metal mesh buffer allocation failed ({byteCount} bytes).");

            return buffer;
        }
    }

    public static void Release(ref MTLBuffer buffer)
    {
        if (buffer.IsNull) return;

        buffer.Dispose();
        buffer = default;
    }
}
