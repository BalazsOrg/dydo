namespace DynaDocs.Tests.Statechart;

using DynaDocs.Services.Statechart;
using DynaDocs.Tests.Integration.GuardHook;
using Dytest.TestTags;

public sealed class StatechartPublishTests
{
    [Theory]
    [Feature("dydo.statechart"), IntegrationTest(typeof(StatechartRunner)), Trap("a run that checked no rule read like a pass, so the last line says it")]
    [InlineData("No rule was checked. The config names none.", "No rule was checked.")]
    [InlineData("Only the deadlock check ran. The config names no rule.", "Only the deadlock check ran.")]
    [InlineData("## Rules that hold", null)]
    [Trait("Job", "trap: DYD-5245, a run that checked no rule read like a pass, so the last line says it")]
    public async Task TheLastLine_SaysWhenNoRuleWasChecked(string line, string? last)
    {
        var root = FixtureRoot.CreateFolder("statechart-publish-");
        try
        {
            var stage = Path.Combine(root, "stage");
            var destination = Path.Combine(root, "chart");
            Directory.CreateDirectory(Path.Combine(stage, "done"));
            var report = $"# Count\n\nTLC reached 3 states.\n{line}\n";
            File.WriteAllText(Path.Combine(stage, "done", "report.md"), report);
            File.WriteAllText(Path.Combine(stage, "verdict.json"), "{\"verdict\":0}");
            using var output = new StringWriter { NewLine = "\n" };

            var status = await StatechartRunner.PublishAsync(stage, 0, destination, output, CancellationToken.None);

            Assert.Equal(0, status);
            Assert.Equal($"{report}\nWrote {destination}\n{(last == null ? "" : last + "\n")}", output.ToString());
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }
}
