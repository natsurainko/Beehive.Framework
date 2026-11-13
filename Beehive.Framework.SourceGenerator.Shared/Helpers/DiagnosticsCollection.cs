using System.Collections.Generic;
using Beehive.Framework.SourceGenerator.Shared.Models;

namespace Beehive.Framework.SourceGenerator.Shared.Helpers;

public class DiagnosticsCollection
{
    private readonly List<Diagnostic> _diagnostics = [];

    public bool HasErrors => _diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);

    public IReadOnlyList<Diagnostic> Items => _diagnostics;

    public void Report(DiagnosticDescriptor descriptor, Location? location, params object?[]? messageArgs)
        => _diagnostics.Add(Diagnostic.Create(descriptor, location, messageArgs));

    public void ReportAt(DiagnosticDescriptor descriptor, BaseXmlModel model, params object?[]? messageArgs)
        => ReportAt(descriptor, model.XmlFile, model.XElement, messageArgs);

    public void ReportAt(DiagnosticDescriptor descriptor, XmlFile xmlFile, XObject? node, params object?[]? messageArgs)
    {
        var location = node is IXmlLineInfo info
            ? XmlHelper.CreateLocation(xmlFile.Path, xmlFile.Text, info)
            : Location.None;
        
        Report(descriptor, location, messageArgs);
    }

    public bool Diagnose(SourceProductionContext? context)
    {
        foreach (var diagnostic in _diagnostics)
            context?.ReportDiagnostic(diagnostic);

        return !HasErrors;
    }
}
