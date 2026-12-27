using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Dydo.Analyzers.Tests;

internal sealed class ProjectOptions(BuildProperties properties) : AnalyzerConfigOptionsProvider
{
    private static readonly AnalyzerConfigOptions None = new PropertyOptions(new Dictionary<string, string>());

    public override AnalyzerConfigOptions GlobalOptions { get; } = new PropertyOptions(properties.Values);

    public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => None;

    public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => None;
}
