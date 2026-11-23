using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace Beehive.Framework.SourceGenerator.Shared.Models;

public enum FieldTypeKind
{
    Float,
    Vector2,
    Vector3,
    Vector4,
    Matrix4x4,
    Layout
}

public class BufferLayoutModel
{
    public const string BufferLayoutQualifiedAttributeName = "Beehive.Framework.Generating.Rendering.BufferLayoutAttribute";
    public const string BufferArrayLengthQualifiedAttributeName = "Beehive.Framework.Generating.Rendering.BufferArrayLengthAttribute";

    public static readonly (string Key, string MetadataName, FieldTypeKind Kind, int Size)[] BufferFieldValueTypes =
    [
        ("float", "System.Single", FieldTypeKind.Float, 4),
        ("float2", "System.Numerics.Vector2", FieldTypeKind.Vector2, 8),
        ("float3", "System.Numerics.Vector3", FieldTypeKind.Vector3, 12),
        ("float4", "System.Numerics.Vector4", FieldTypeKind.Vector4, 16),
        ("matrix4x4", "System.Numerics.Matrix4x4", FieldTypeKind.Matrix4x4, 64)
    ];

    public static ImmutableDictionary<string, INamedTypeSymbol> GetNumericsSymbols(Compilation compilation)
    {
        return BufferFieldValueTypes.ToImmutableDictionary(
            type => type.Key,
            type => compilation.GetTypeByMetadataName(type.MetadataName)!);
    }

    public string Name { get; set; } = null!;

    public BufferFieldModel[] Fields { get; set; } = [];
    
    public class BufferFieldModel
    {
        public string Name { get; set; } = null!;
        
        public FieldTypeKind Type { get; set; }
        
        public int? ArrayLength { get; set; }
        
        public string? LayoutTypeName { get; set; }
        
        public bool IsPadding { get; set; }
    }
    
    private static readonly SymbolDisplayFormat LayoutTypeNameFormat =
        SymbolDisplayFormat.FullyQualifiedFormat.WithGlobalNamespaceStyle(SymbolDisplayGlobalNamespaceStyle.Omitted);

    public static BufferLayoutModel Parse(
        INamedTypeSymbol typeSymbol,
        ImmutableDictionary<string, INamedTypeSymbol> numericsSymbols,
        CancellationToken cancellationToken = default)
    {
        var properties = GetOrderedProperties(typeSymbol);
        
        List<BufferFieldModel> fields = [];
        HashSet<string> names = new( properties.Select(property => property.Name), StringComparer.Ordinal);

        const int rowSize = 16;
        int paddingIndex = 0;
        int rowUsed = 0;

        foreach (var property in properties)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!TryParseField(property, numericsSymbols, cancellationToken,
                    out var field, out var size)) continue;

            var startsNewRow =
                field.ArrayLength.HasValue ||
                field.Type is FieldTypeKind.Layout or FieldTypeKind.Matrix4x4 or FieldTypeKind.Vector4;

            if (startsNewRow || rowUsed + size > rowSize)
            {
                AddPadding((rowSize - rowUsed) % rowSize);
                rowUsed = 0;
            }

            fields.Add(field);
            rowUsed = startsNewRow ? 0 : (rowUsed + size) % rowSize;
        }
        
        AddPadding(fields.Count == 0 ? rowSize : (rowSize - rowUsed) % rowSize);

        var model = new BufferLayoutModel
        {
            Name = typeSymbol.Name,
            Fields = [.. fields]
        };

        return model;

        void AddPadding(int byteCount)
        {
            for (var offset = 0; offset < byteCount; offset += 4)
            {
                string name;
                do
                {
                    name = $"__padding{paddingIndex++}";
                }
                while (!names.Add(name));

                fields.Add(new BufferFieldModel
                {
                    Name = name,
                    Type = FieldTypeKind.Float,
                    IsPadding = true
                });
            }
        }
    }
    
    private static IPropertySymbol[] GetOrderedProperties(INamedTypeSymbol typeSymbol)
    {
        var treeOrder = typeSymbol.DeclaringSyntaxReferences
            .Select(reference => reference.SyntaxTree)
            .Distinct()
            .Select((tree, index) => (tree, index))
            .ToDictionary(item => item.tree, item => item.index);

        return typeSymbol.GetMembers()
            .OfType<IPropertySymbol>()
            .Where(property => !property.IsStatic && !property.IsImplicitlyDeclared)
            .Select(property => (
                Property: property,
                Location: property.Locations.First(location => location.IsInSource)))
            .OrderBy(item => treeOrder[item.Location.SourceTree!])
            .ThenBy(item => item.Location.SourceSpan.Start)
            .Select(item => item.Property)
            .ToArray();
    }
    
    private static bool TryParseField(
        IPropertySymbol property,
        ImmutableDictionary<string, INamedTypeSymbol> numericsSymbols,
        CancellationToken cancellationToken,
        out BufferFieldModel field,
        out int size)
    {
        field = null!;
        size = 0;

        if (property.IsIndexer ||
            property.ExplicitInterfaceImplementations.Length != 0 ||
            property.ReturnsByRef ||
            property.ReturnsByRefReadonly ||
            property.Name == "Layout")
        {
            return false;
        }
        
        var span = property.Type as INamedTypeSymbol;
        if (span is not null &&
            !(span is { IsRefLikeType: true, Name: "Span", TypeArguments.Length: 1 } &&
              span.ContainingNamespace.ToDisplayString() == "System"))
        {
            span = null;
        }
        
        var sourceType = span?.TypeArguments[0] ?? property.Type;
        if (!TryResolveFieldType(
                sourceType, numericsSymbols,
                out var type, out size, out var layoutTypeName))
        {
            return false;
        }

        if (type == FieldTypeKind.Layout &&
            ContainsCycle(
                (INamedTypeSymbol)sourceType,
                new HashSet<ISymbol>(SymbolEqualityComparer.Default),
                new HashSet<ISymbol>(SymbolEqualityComparer.Default),
                cancellationToken))
        {
            return false;
        }

        int? arrayLength = null;
        if (span != null)
        {
            if (!TryParseArrayLength(property, type, out var length)) return false;

            arrayLength = length;
        }

        field = new BufferFieldModel
        {
            Name = property.Name,
            Type = type,
            LayoutTypeName = layoutTypeName,
            ArrayLength = arrayLength
        };

        return true;
    }
    
    private static bool TryResolveFieldType(
        ITypeSymbol sourceType,
        ImmutableDictionary<string, INamedTypeSymbol> numericsSymbols,
        out FieldTypeKind type,
        out int size,
        out string? layoutTypeName)
    {
        type = default;
        size = 0;
        layoutTypeName = null;

        foreach (var valueType in BufferFieldValueTypes)
        {
            if (!SymbolEqualityComparer.Default.Equals(sourceType, numericsSymbols[valueType.Key]))
                continue;

            type = valueType.Kind;
            size = valueType.Size;
            return true;
        }

        if (sourceType is not INamedTypeSymbol { TypeKind: TypeKind.Class } layoutType ||
            !HasLayoutAttribute(layoutType)) return false;

        type = FieldTypeKind.Layout;
        layoutTypeName = layoutType
            .WithNullableAnnotation(NullableAnnotation.None)
            .ToDisplayString(LayoutTypeNameFormat);

        return true;
    }
    
    private static bool TryParseArrayLength(
        IPropertySymbol property,
        FieldTypeKind elementType,
        out int length)
    {
        length = 0;

        if (elementType is not (FieldTypeKind.Vector4 or FieldTypeKind.Matrix4x4 or FieldTypeKind.Layout))
            return false;

        var attribute = property.GetAttributes().FirstOrDefault(attribute =>
            attribute.AttributeClass?.ToDisplayString() == BufferArrayLengthQualifiedAttributeName);

        if (attribute == null ||
            attribute.ConstructorArguments.Length != 1 ||
            attribute.ConstructorArguments[0].Value is not int value ||
            value <= 0)
        {
            return false;
        }

        length = value;
        return true;
    }
    
    private static bool ContainsCycle(INamedTypeSymbol type, HashSet<ISymbol> active, HashSet<ISymbol> complete, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        
        var key = type.OriginalDefinition;
        if (!active.Add(key)) return true;

        if (complete.Contains(key))
        {
            active.Remove(key);
            return false;
        }

        foreach (var property in type.GetMembers()
                     .OfType<IPropertySymbol>()
                     .Where(property => !property.IsStatic))
        {
            var nextType = property.Type is IArrayTypeSymbol array
                ? array.ElementType
                : property.Type;

            if (nextType is INamedTypeSymbol named &&
                HasLayoutAttribute(named) &&
                ContainsCycle(named, active, complete, cancellationToken))
            {
                return true;
            }
        }

        active.Remove(key);
        complete.Add(key);
        return false;
    }
    
    private static bool HasLayoutAttribute(INamedTypeSymbol type) => type
        .GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == BufferLayoutQualifiedAttributeName);
}
