using System.Collections.Immutable;
using System.Reflection;
using Dytest.TestTags;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit.Abstractions;

namespace Dydo.Analyzers.Tests.Speed;

[Collection(nameof(SpeedBudgetTests))]
public sealed class SpeedBudgetTests(ITestOutputHelper output)
{
    private const double Ceiling = 2;

    private const int Warmups = 3;

    private const int Runs = 11;

    private static readonly string[] References =
    [
        "SA1004DocumentationLinesMustBeginWithSingleSpace",
        "SA1005SingleLineCommentsMustBeginWithSingleSpace",
        "SA1028CodeMustNotContainTrailingWhitespace",
        "SA1120CommentsMustContainText",
        "SA1512SingleLineCommentsMustNotBeFollowedByBlankLine",
        "SA1515SingleLineCommentMustBePrecededByBlankLine",
        "SA1600ElementsMustBeDocumented",
        "SA1629DocumentationTextMustEndWithAPeriod",
    ];

    private static readonly string SpeedFolder = Path.Combine(AppContext.BaseDirectory, "Speed");

    [Fact]
    [Feature("dydo.analyzers"), IntegrationTest(typeof(CommentFormAnalyzer)), Contract("DYDA001 costs at most twice the median reference StyleCop analyzer on a fixture that passes it")]
    [Trait("Job", "contract: DYD-1609 acceptance 8 - DYDA001 costs at most twice the median reference StyleCop analyzer on a fixture that passes it")]
    public async Task DYDA001_costs_at_most_twice_the_median_reference_analyzer()
    {
        var comment = new CommentFormAnalyzer();
        var references = StyleCopAnalyzers();
        var analyzers = references.Prepend<DiagnosticAnalyzer>(comment).ToImmutableArray();
        var trees = Fixture();
        Assert.NotEmpty(trees);

        for (var run = 0; run < Warmups; run++)
        {
            await Times(trees, analyzers);
        }

        var ratios = new List<double>();
        for (var run = 0; run < Runs; run++)
        {
            var times = await Times(trees, analyzers);
            ratios.Add(times[comment] / Median(references.Select(reference => times[reference])));
        }

        var verdict = Median(ratios);
        var measured = string.Join(' ', ratios.Select(ratio => ratio.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)));
        output.WriteLine($"DYDA001 over the median reference analyzer, {Runs} runs: median {verdict:F3}; {measured}");
        Assert.True(verdict <= Ceiling, $"DYDA001 costs {verdict:F3}x the median reference analyzer, above {Ceiling}x; ratios {measured}");
    }

    private static List<DiagnosticAnalyzer> StyleCopAnalyzers()
    {
        var types = Assembly.LoadFrom(Path.Combine(SpeedFolder, "StyleCop.Analyzers.dll")).GetTypes();
        return [.. References.Select(name => (DiagnosticAnalyzer)Activator.CreateInstance(types.Single(type => type.Name == name))!)];
    }

    private static List<SyntaxTree> Fixture()
    {
        var options = new CSharpParseOptions(LanguageVersion.Latest, DocumentationMode.Parse);
        return [.. Directory.GetFiles(Path.Combine(SpeedFolder, "Fixture"), "*.cs.txt")
            .Order(StringComparer.Ordinal)
            .Select(path => CSharpSyntaxTree.ParseText(File.ReadAllText(path), options, Path.GetFileNameWithoutExtension(path)))];
    }

    private static IEnumerable<MetadataReference> RuntimeReferences()
    {
        var runtime = Path.GetDirectoryName(typeof(object).Assembly.Location);
        return ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Where(path => Path.GetDirectoryName(path) == runtime)
            .Select(path => MetadataReference.CreateFromFile(path));
    }

    private static async Task<Dictionary<DiagnosticAnalyzer, double>> Times(List<SyntaxTree> trees, ImmutableArray<DiagnosticAnalyzer> analyzers)
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        var compilation = CSharpCompilation.Create("Fixture", trees, RuntimeReferences(), new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var failures = new List<string>();
        var options = new CompilationWithAnalyzersOptions(
            new AnalyzerOptions([], new ProjectOptions(BuildProperties.Packable)),
            (exception, analyzer, _) => failures.Add($"{analyzer.GetType().Name}: {exception.Message}"),
            concurrentAnalysis: false,
            logAnalyzerExecutionTime: true);
        var withAnalyzers = compilation.WithAnalyzers(analyzers, options);
        var diagnostics = await withAnalyzers.GetAnalyzerDiagnosticsAsync();
        Assert.Empty(failures);
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Id == CommentFormAnalyzer.DiagnosticId);

        var times = new Dictionary<DiagnosticAnalyzer, double>();
        foreach (var analyzer in analyzers)
        {
            times[analyzer] = (await withAnalyzers.GetAnalyzerTelemetryInfoAsync(analyzer, CancellationToken.None)).ExecutionTime.TotalMilliseconds;
        }

        return times;
    }

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToList();
        var middle = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
    }
}
