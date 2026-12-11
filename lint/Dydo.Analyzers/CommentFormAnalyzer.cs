using System;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Dydo.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CommentFormAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "DYDA001";

    public const string ReasonKey = "reason";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "A comment is one of dydo DR 074's allowed forms",
        "{0}. Code carries no prose: say it in a name, a type or a test, or record it in a DR or an issue. "
            + "A comment is only TODO(remove-when: …), QUIRK(<upstream>): …, a tool directive, "
            + "or a doc comment on the published surface (dydo DR 074).",
        "Comments",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            if (PublishedSurface.IsPublishedProject(start.Options.AnalyzerConfigOptionsProvider.GlobalOptions))
            {
                start.RegisterSemanticModelAction(model => Analyze(
                    model.SemanticModel.SyntaxTree,
                    member => PublishedSurface.IsExternallyVisible(model.SemanticModel, member, model.CancellationToken),
                    model.ReportDiagnostic,
                    model.CancellationToken));
            }
            else
            {
                start.RegisterSyntaxTreeAction(tree => Analyze(tree.Tree, _ => false, tree.ReportDiagnostic, tree.CancellationToken));
            }
        });
    }

    private static void Analyze(
        SyntaxTree tree,
        Func<MemberDeclarationSyntax, bool> isPublished,
        Action<Diagnostic> report,
        CancellationToken cancellationToken)
    {
        foreach (var block in CommentScan.Blocks(tree.GetRoot(cancellationToken)))
        {
            if (CommentRule.Evaluate(block, isPublished) is { } violation)
            {
                var properties = ImmutableDictionary<string, string?>.Empty.Add(ReasonKey, violation.Reason);
                report(Diagnostic.Create(Rule, Location.Create(tree, block.Span), properties, violation.Fragment));
            }
        }
    }
}
