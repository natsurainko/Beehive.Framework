using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace Beehive.Framework.SourceGenerator.Shared.Models;

public class InputLayoutModel
{
    public const string InputLayoutQualifiedAttributeName = "Beehive.Framework.Generating.Rendering.InputLayoutAttribute";
    public const string InputSemanticsQualifiedAttributeName = "Beehive.Framework.Generating.Rendering.InputSemanticsAttribute";
    
    public string Name { get; set; } = null!;
    
    public InputFieldModel[] Fields { get; set; } = [];
    
    public class InputFieldModel
    {
        public string Name { get; set; } = null!;
        
        /// <summary>
        /// float, float2, float3, float4
        /// </summary>
        public string Type { get; set; } = null!;

        public string Semantic { get; set; } = null!;

        public int SemanticIndex { get; set; } = 0;
    }

    public static InputLayoutModel Parse(
        INamedTypeSymbol symbol,
        ImmutableDictionary<ITypeSymbol, string> numericsSymbols,
        CancellationToken cancellationToken = default)
    {
        List<InputFieldModel> parsedFields = [];
        Dictionary<string, int> semanticCount = [];

        foreach (var fieldSymbol in GetOrderedFields(symbol))
        {
            cancellationToken.ThrowIfCancellationRequested();
            
            if (TryParseField(fieldSymbol, numericsSymbols, semanticCount, out var field))
                parsedFields.Add(field!);
        }

        return new InputLayoutModel
        {
            Name = symbol.Name,
            Fields = [.. parsedFields]
        };
    }
    
    private static IFieldSymbol[] GetOrderedFields(INamedTypeSymbol typeSymbol)
    {
        var treeOrder = typeSymbol.DeclaringSyntaxReferences
            .Select(reference => reference.SyntaxTree)
            .Distinct()
            .Select((tree, index) => (tree, index))
            .ToDictionary(item => item.tree, item => item.index);

        return typeSymbol.GetMembers()
            .OfType<IFieldSymbol>()
            .Where(f => !f.IsStatic && !f.IsImplicitlyDeclared)
            .OrderBy(f =>
            {
                var location = f.Locations.First(location => location.IsInSource);
                return (treeOrder[location.SourceTree!], location.SourceSpan.Start);
            })
            .ToArray();
    }
    
    private static bool TryParseField(IFieldSymbol fieldSymbol, 
        ImmutableDictionary<ITypeSymbol, string> numericsSymbols,
        Dictionary<string, int> semanticCount,
        out InputFieldModel? field)
    {
        field = null;

        if (!numericsSymbols.TryGetValue(fieldSymbol.Type, out var numericType)) return false;
        if (!TryParseSemantics(fieldSymbol, out var semantic)) return false;
        if (!semanticCount.ContainsKey(semantic!)) semanticCount.Add(semantic!, 0);
        
        field = new InputFieldModel
        {
            Name = fieldSymbol.Name,
            Type = numericType,
            Semantic = semantic!,
            SemanticIndex = semanticCount[semantic!]++
        };

        return true;
    }

    private static bool TryParseSemantics(IFieldSymbol field, out string? semantic)
    {
        semantic = null;
        
        var attribute = field.GetAttributes().FirstOrDefault(attribute =>
            attribute.AttributeClass?.ToDisplayString() == InputSemanticsQualifiedAttributeName);
        if (attribute == null || attribute.ConstructorArguments.Length != 1) return false;
        
        var arg = attribute.ConstructorArguments[0];
        if (arg.Kind != TypedConstantKind.Enum ||
            arg.Type is not INamedTypeSymbol enumType ||
            arg.Value is null)
        {
            return false;
        }
        
        foreach (var member in enumType.GetMembers().OfType<IFieldSymbol>())
        {
            if (!member.HasConstantValue ||
                member.ConstantValue is null ||
                Convert.ToInt64(member.ConstantValue) != Convert.ToInt64(arg.Value)) continue;
            
            semantic = member.Name;
            return true;
        }
        
        return false;
    }
}
