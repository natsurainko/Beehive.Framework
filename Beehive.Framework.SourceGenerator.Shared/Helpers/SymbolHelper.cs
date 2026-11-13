namespace Beehive.Framework.SourceGenerator.Shared.Helpers;

public static class SymbolHelper
{
    public static bool ImplementsInterface(this INamedTypeSymbol type, INamedTypeSymbol? interfaceType)
    {
        if (interfaceType == null) return false;
        
        return type.TypeKind != TypeKind.Interface
               && type.AllInterfaces.Any(i =>
                   SymbolEqualityComparer.Default.Equals(i, interfaceType));
    }
}
