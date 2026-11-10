using System.Collections.Generic;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Helpers;

public class DiagnosticsCollection
{
    private readonly List<Diagnostic> _diagnostics = [];
    
    public void Report(DiagnosticDescriptor descriptor, Location? location, params object?[]? messageArgs) 
        => _diagnostics.Add(Diagnostic.Create(descriptor, location, messageArgs));

    public bool Diagnose(SourceProductionContext? context)
    {
        if (_diagnostics.Count == 0) return true;
        foreach (var diagnostic in _diagnostics)
            context?.ReportDiagnostic(diagnostic);
        
        return false;
    }
}
