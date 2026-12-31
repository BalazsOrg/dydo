using System;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Dydo.Analyzers;

internal static class PublishedSurface
{
    internal const string IsPackableKey = "build_property.DydoAnalyzersIsPackable";

    internal const string PackageIdKey = "build_property.DydoAnalyzersPackageId";

    internal static bool IsPublishedProject(AnalyzerConfigOptions options) =>
        (options.TryGetValue(IsPackableKey, out var packable) && string.Equals(packable.Trim(), "true", StringComparison.OrdinalIgnoreCase))
        || (options.TryGetValue(PackageIdKey, out var packageId) && !string.IsNullOrWhiteSpace(packageId));

    internal static bool IsExternallyVisible(SemanticModel model, MemberDeclarationSyntax member, CancellationToken cancellationToken)
    {
        var symbol = member is BaseFieldDeclarationSyntax field
            ? field.Declaration.Variables.Select(variable => model.GetDeclaredSymbol(variable, cancellationToken)).FirstOrDefault()
            : model.GetDeclaredSymbol(member, cancellationToken);
        if (symbol is null)
        {
            return false;
        }

        for (ISymbol? current = symbol; current is not null; current = current.ContainingType)
        {
            if (current.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal))
            {
                return false;
            }
        }

        return true;
    }
}
