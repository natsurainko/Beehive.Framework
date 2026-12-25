using System.Runtime.InteropServices;
using Metal.NET;

namespace Beehive.Framework.Metal.Graphics;

internal static partial class MetalDiagnostics
{
    // Metal.NET 3.0 exposes only domain, code and localizedDescription on NSError.
    // Ask for the native description too: it can include compiler diagnostics in NSUnderlyingError.
    [LibraryImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static partial nint GetObject(nint receiver, nint selector);

    public static string Describe(NSError error)
    {
        if (error.IsNull) return "Metal returned nil without an NSError.";
        string summary = $"NSError domain={error.Domain}, code={error.Code}: {error.LocalizedDescription}";
        Selector description = "description";
        var detail = new NSString(GetObject(error.NativePtr, description.NativePtr));
        return detail.IsNull ? summary : $"{summary}\n  {detail}";
    }
}
