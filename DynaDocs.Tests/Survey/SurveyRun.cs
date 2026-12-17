namespace DynaDocs.Tests.Survey;

/// <summary>A <c>dydo survey</c> run through the registered command line, its output split into lines.</summary>
internal sealed record SurveyRun(int Code, string Stdout, string Stderr)
{
    /// <summary>The findings 4.0.0 keeps (DR 063 §4 as DR 070 amends it): the ledger kinds and
    /// <c>started-unassigned</c> retire, so a case reads only these.</summary>
    public static readonly HashSet<string> KeptKinds = ["unblocked", "pickable", "uncontracted", "question-no-priority"];

    public static SurveyRun Run(params string[] arguments)
    {
        var (code, stdout, stderr) = DydoCli.Run(["survey", .. arguments]);
        return new SurveyRun(code, stdout, stderr);
    }

    public string[] Lines => Stdout.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Each printed finding of a kept kind, whole, in printed order.</summary>
    public List<string> Kept => [.. Lines.Skip(1).Where(line => KeptKinds.Contains(line.Split(' ')[0]))];

    /// <summary>Each kept finding as <c>kind KEY</c>, in printed order.</summary>
    public List<string> Keys => [.. Kept.Select(line => string.Join(' ', line.Split(' ').Take(2)))];

    public List<string> KeysOf(string kind) =>
        [.. Keys.Where(key => key.StartsWith(kind + " ", StringComparison.Ordinal)).Select(key => key[(kind.Length + 1)..])];
}
