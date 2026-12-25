namespace Beehive.Framework.Graphics.Buffers;

public readonly struct GraphicsBufferHandle(ulong handle)
{
    public readonly ulong Handle = handle;
    
    public unsafe void* AsPointer() => (void*)Handle;
    
    public unsafe T* AsPointer<T>() where T : unmanaged => (T*)Handle;
}
