namespace DynaDocs.Tests.Survey;

internal sealed record SurveyRun(int Code, string Stdout, string Stderr)
{
    public static SurveyRun Run(params string[] arguments)
    {
        var (code, stdout, stderr) = DydoCli.Run(["survey", .. arguments]);
        return new SurveyRun(code, stdout, stderr);
    }

    public string[] Lines => Stdout.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);

    public List<string> Findings => [.. Lines.Skip(1)];

    public List<string> Keys => [.. Findings.Select(line => string.Join(' ', line.Split(' ').Take(2)))];

    public List<string> KeysOf(string kind) =>
        [.. Keys.Where(key => key.StartsWith(kind + " ", StringComparison.Ordinal)).Select(key => key[(kind.Length + 1)..])];
}
