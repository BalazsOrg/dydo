using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Dydo.Analyzers.Tests;

internal static class Analysis
{
    private const string Control = "// control";

    private static readonly DocumentationMode[] Modes = [DocumentationMode.None, DocumentationMode.Parse];

    private static readonly MetadataReference[] References = [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)];

    internal static async Task<IReadOnlyList<Diagnostic>> Diagnostics(
        IEnumerable<(string Source, string Path)> files, BuildProperties properties, DocumentationMode mode)
    {
        var options = new CSharpParseOptions(LanguageVersion.Latest, mode);
        var trees = files.Select(file => CSharpSyntaxTree.ParseText(file.Source, options, file.Path));
        var compilation = CSharpCompilation.Create("Example", trees, References, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var analyzerOptions = new AnalyzerOptions(ImmutableArray<AdditionalText>.Empty, new ProjectOptions(properties));
        var diagnostics = await compilation
            .WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new CommentFormAnalyzer()), analyzerOptions)
            .GetAnalyzerDiagnosticsAsync();
        Assert.All(diagnostics, diagnostic => Assert.Equal(CommentFormAnalyzer.DiagnosticId, diagnostic.Id));
        return [.. diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start)];
    }

    internal static async Task AssertPasses(string source, BuildProperties? properties = null)
    {
        var withControl = $"{source}\n{Control}\n";
        foreach (var mode in Modes)
        {
            var diagnostic = Assert.Single(await Diagnostics([(withControl, "Example.cs")], properties ?? BuildProperties.Packable, mode));
            Assert.Equal(source.Length + 1, diagnostic.Location.SourceSpan.Start);
            Assert.Equal("form", Reason(diagnostic));
        }
    }

    internal static async Task AssertFails(string source, string reason, int line = 1, BuildProperties? properties = null)
    {
        foreach (var mode in Modes)
        {
            var diagnostic = Assert.Single(await Diagnostics([(source, "Example.cs")], properties ?? BuildProperties.Packable, mode));
            Assert.Equal((reason, line), (Reason(diagnostic), Line(diagnostic)));
        }
    }

    internal static string Reason(Diagnostic diagnostic) => diagnostic.Properties[CommentFormAnalyzer.ReasonKey]!;

    internal static int Line(Diagnostic diagnostic) => diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1;

    internal static string Message(Diagnostic diagnostic) => diagnostic.GetMessage(CultureInfo.InvariantCulture);
}
