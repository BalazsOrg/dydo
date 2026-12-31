namespace DynaDocs.Tests.Commands;

using System.Diagnostics;
using DynaDocs.Services;
using DynaDocs.Tests.Docs;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class DecisionCitationCostTests
{
    private const string Head = "---\narea: project\ntype: decision\nstatus: accepted\ndate: 2025-01-15\n";
    private const string Tail = "\n---\n\n# One\n";
    private const int Pieces = 50;

    [Theory]
    [Feature("dydo.docs"), IntegrationTest(typeof(DecisionCitation)), Trap("the reader's time grew with the square of a record's size; the cost of small records with as many lines is the yardstick, so a loaded machine slows both sides")]
    [InlineData("applies: [", "a,", "a]", 400_000)]
    [InlineData("", "applies: a\n", "", 100_000)]
    [InlineData("applies:\n  - a\n", "   a\n", "", 100_000)]
    [Trait("Job", "trap: DYD-3929 the reader's time grew with the square of a record's size; the cost of small records with as many lines is the yardstick, so a loaded machine slows both sides")]
    public void ALargeRecordCostsWhatSmallOnesOfTheSameTotalSizeCost(string start, string part, string end, int count)
    {
        string Record(int parts) => Head + start + string.Concat(Enumerable.Repeat(part, parts)) + end + Tail;
        var (large, small) = (Record(count), Record(count / Pieces));

        var (one, many) = (double.MaxValue, double.MaxValue);
        for (var round = 0; round < 3; round++)
        {
            one = Math.Min(one, Milliseconds(large, 1));
            many = Math.Min(many, Milliseconds(small, Pieces));
        }

        Assert.True(one < 8 * many, $"one record {one:F0} ms, {Pieces} records of the same total size {many:F0} ms");
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("every hyphen prefix of a slug was kept as a list of its own, and every citation of one slug searched the lists again")]
    [InlineData(2_000, true, 30_000)]
    [InlineData(20_000, false, 6_000)]
    [Trait("Job", "trap: DYD-3908 every hyphen prefix of a slug was kept as a list of its own, and every citation of one slug searched the lists again")]
    public void ACitationCostsLittleMemory(int count, bool distinct, int limit)
    {
        using var docs = new DocsCase();
        docs.WriteFile("skills/engineering/acme-principles/SKILL.md", "# Principles\n\n## Design\n\n- [acme-simple](resources/acme-simple.md) - Now.\n");
        var slugs = Enumerable.Range(0, count).Select(n => distinct ? string.Join('-', $"{n:D6}{new string('a', 44)}".AsEnumerable()) : "acme-no");
        docs.Write("project/decisions/001-one.md", Head + $"applies: [{string.Join(", ", slugs)}]" + Tail);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var (_, output) = docs.Expect(0, "check");
        var each = (GC.GetAllocatedBytesForCurrentThread() - before) / count;

        Assert.Contains($"Found 0 errors, {count} warnings", output);
        Assert.True(each < limit, $"{each} bytes per citation");
    }

    private static double Milliseconds(string record, int times)
    {
        var clock = Stopwatch.StartNew();
        for (var i = 0; i < times; i++) Assert.NotNull(DecisionCitation.Read(record).Last());
        return clock.Elapsed.TotalMilliseconds;
    }
}
