using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace Beehive.Framework.SourceGenerator.Shared.Models;

public class BufferLayoutModel
{
    public const string BufferLayoutQualifiedAttributeName = "Beehive.Framework.Generating.Rendering.BufferLayoutAttribute";
    public const string BufferArrayLengthQualifiedAttributeName = "Beehive.Framework.Generating.Rendering.BufferArrayLengthAttribute";

    public string Name { get; set; } = null!;

    public BufferFieldModel[] Fields { get; set; } = [];
    
    public class BufferFieldModel
    {
        public string Name { get; set; } = null!;

        /// <summary>
        /// float, float2, float3, float4, matrix4x4, layout
        /// </summary>
        public string Type { get; set; } = null!;
        
        public int? ArrayLength { get; set; }
        
        public string? LayoutTypeName { get; set; }
        
        public bool IsPadding { get; set; }
    }

    public static BufferLayoutModel Parse(
        INamedTypeSymbol typeSymbol,
        ImmutableDictionary<ITypeSymbol, string> numericsSymbols,
        CancellationToken cancellationToken = default)
    {
        var properties = GetOrderedProperties(typeSymbol);
        
        List<BufferFieldModel> parsedFields = [];
        foreach (var property in properties)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (TryParseField(property, numericsSymbols, out var field))
                parsedFields.Add(field);
        }

        List<BufferFieldModel> fields = [];
        HashSet<string> names = new( properties.Select(property => property.Name), StringComparer.Ordinal);

        const int rowSize = 16;
        int paddingIndex = 0;
        int rowUsed = 0;

        for (var index = 0; index < parsedFields.Count; index++)
        {
            var field = parsedFields[index];

            // These types always occupy whole rows. The previous iteration has already patched
            // the row up to a 16-byte boundary, so they can be added directly.
            if (StartsNewRow(field))
            {
                fields.Add(field);
                continue;
            }

            var size = GetNumericsTypeSize(field.Type);
            if (rowUsed + size > rowSize)
            {
                AddPadding(rowSize - rowUsed);
                rowUsed = 0;
            }

            fields.Add(field);
            rowUsed += size;

            // Consume the remaining bytes of this row immediately so the next iteration is aligned.
            if (index + 1 == parsedFields.Count ||
                StartsNewRow(parsedFields[index + 1]) ||
                rowUsed + GetNumericsTypeSize(parsedFields[index + 1].Type) > rowSize)
            {
                AddPadding(rowSize - rowUsed);
                rowUsed = 0;
            }
        }

        AddPadding(fields.Count == 0 ? rowSize : (rowSize - rowUsed) % rowSize);

        var model = new BufferLayoutModel
        {
            Name = typeSymbol.Name,
            Fields = [.. fields]
        };

        return model;

        static bool StartsNewRow(BufferFieldModel field) =>
            field.ArrayLength.HasValue ||
            field.Type is "layout" or "matrix4x4" or "float4";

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
                    Type = "float",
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
            .OrderBy(property =>
            {
                var location = property.Locations.First(location => location.IsInSource);
                return (treeOrder[location.SourceTree!], location.SourceSpan.Start);
            })
            .ToArray();
    }
    
    private static bool TryParseField(
        IPropertySymbol property,
        ImmutableDictionary<ITypeSymbol, string> numericsSymbols,
        out BufferFieldModel field)
    {
        field = null!;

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
                out var type, out var layoutTypeName))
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
        ImmutableDictionary<ITypeSymbol, string> numericsSymbols,
        out string type,
        out string? layoutTypeName)
    {
        type = null!;
        layoutTypeName = null;

        if (numericsSymbols.TryGetValue(sourceType, out var numericType))
        {
            type = numericType;
            return true;
        }

        if (sourceType is not INamedTypeSymbol { TypeKind: TypeKind.Class } layoutType ||
            !HasLayoutAttribute(layoutType)) return false;

        type = "layout";
        layoutTypeName = layoutType
            .WithNullableAnnotation(NullableAnnotation.None)
            .ToDisplayString(LayoutTypeNameFormat);

        return true;
    }

    private static int GetNumericsTypeSize(string type) => type switch
    {
        "float" => 4,
        "float2" => 8,
        "float3" => 12,
        "float4" => 16,
        "matrix4x4" => 64,
        // Nested layouts are always padded to a 16-byte boundary and start a new row.
        "layout" => 0,
        _ => throw new InvalidOperationException($"Unknown field type '{type}'.")
    };

    private static bool TryParseArrayLength(IPropertySymbol property, string elementType, out int length)
    {
        length = 0;

        if (elementType is not ("float4" or "matrix4x4" or "layout"))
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
    
    private static readonly SymbolDisplayFormat LayoutTypeNameFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .WithGlobalNamespaceStyle(SymbolDisplayGlobalNamespaceStyle.Omitted);
    
    private static bool HasLayoutAttribute(INamedTypeSymbol type) => type
        .GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == BufferLayoutQualifiedAttributeName);
}
