namespace Beehive.Framework.Direct3D12;

public static class Constants
{
    public static readonly Guid DXGI_DEBUG_ALL = new("e48ae283-da80-490b-87e6-43e9a9cfda08");
    public static readonly Guid DXGI_DEBUG_DXGI = new("25cddaa4-b1c6-47e1-ac3e-98875b5a2e2a");
    
    public const uint DXGI_MWA_NO_ALT_ENTER = 0x2;
    
    public const int S_OK = 0;
    public const int E_FAIL = unchecked((int)0x80004005);
    
    public const double BytesPerMiB = 1024.0 * 1024.0;
}
