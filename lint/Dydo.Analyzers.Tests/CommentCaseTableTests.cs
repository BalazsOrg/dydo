using System.Text.Json;
using Dytest.TestTags;

namespace Dydo.Analyzers.Tests;

public sealed class CommentCaseTableTests
{
    private static readonly string[] Keys = ["from", "comment", "expect", "only", "regraded"];

    private static readonly string[] Expectations =
        ["pass", "form", "reason","surface", "summary-lines", "tag-lines", "tag", "path", "file-line", "hash", "time-word"];

    public static TheoryData<string, string, string> Cases()
    {
        var cases = new TheoryData<string, string, string>();
        foreach (var row in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "comment-cases"), "*.json").Order(StringComparer.Ordinal).SelectMany(Rows))
        {
            Assert.All(row.EnumerateObject(), property => Assert.Contains(property.Name, Keys));
            var expect = row.GetProperty("expect").GetString()!;
            Assert.Contains(expect, Expectations);
            if (!row.TryGetProperty("only", out var only) || only.GetString() == "cs")
            {
                cases.Add(row.GetProperty("from").GetString()!, JsonSerializer.Serialize(row.GetProperty("comment").GetString()!), expect);
            }
        }

        return cases;
    }

    private static JsonElement[] Rows(string path) => JsonSerializer.Deserialize<JsonElement[]>(File.ReadAllText(path))!;

    [Theory]
    [Feature("dydo.analyzers"), IntegrationTest(typeof(CommentFormAnalyzer)), Contract("DR 074 §3, §5 and §7 - each case on the shared table passes or fails for its stated reason")]
    [Trait("Job", "contract: DR 074 §3, §5 and §7 - each case on the shared table passes or fails for its stated reason")]
    [MemberData(nameof(Cases))]
    public async Task Each_case_meets_its_expectation(string from, string comment, string expect)
    {
        Assert.NotEmpty(from);
        comment = JsonSerializer.Deserialize<string>(comment)!;
        var source = $"namespace Cases;\n{comment}\npublic class Example\n{{\n}}\n";
        if (expect == "pass")
        {
            await Analysis.AssertPasses(source);
        }
        else
        {
            await Analysis.AssertFails(source, expect, line: 2);
        }
    }
}
