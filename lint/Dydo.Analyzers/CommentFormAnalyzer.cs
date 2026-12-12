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
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            if (PublishedSurface.IsPublishedProject(start.Options.AnalyzerConfigOptionsProvider.GlobalOptions))
            {
                start.RegisterSemanticModelAction(AnalyzePublished);
            }
            else
            {
                start.RegisterSyntaxTreeAction(AnalyzeUnpublished);
            }
        });
    }

    private static void AnalyzePublished(SemanticModelAnalysisContext context)
    {
        if (!context.IsGeneratedCode)
        {
            var model = context.SemanticModel;
            Analyze(model.SyntaxTree, member => PublishedSurface.IsExternallyVisible(model, member, context.CancellationToken), context.ReportDiagnostic, context.CancellationToken);
        }
    }

    private static void AnalyzeUnpublished(SyntaxTreeAnalysisContext context)
    {
        if (!context.IsGeneratedCode)
        {
            Analyze(context.Tree, _ => false, context.ReportDiagnostic, context.CancellationToken);
        }
    }

    private static void Analyze(
        SyntaxTree tree,
        Func<MemberDeclarationSyntax, bool> isPublished,
        Action<Diagnostic> report,
        CancellationToken cancellationToken)
    {
        foreach (var block in CommentScan.Blocks(tree, cancellationToken))
        {
            if (CommentRule.Evaluate(block, isPublished) is { } violation)
            {
                report(Diagnostic.Create(Rule, Location.Create(tree, block.Span), violation.Properties, violation.Fragment));
            }
        }

        foreach (var pragma in ToolDirective.PragmasWithoutComment(tree.GetRoot(cancellationToken)))
        {
            report(Diagnostic.Create(Rule, Location.Create(tree, pragma.Span), Violation.NoReason.Properties, Violation.NoReason.Fragment));
        }
    }
}
