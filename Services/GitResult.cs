namespace DynaDocs.Services;

using System.Text;

internal sealed record GitResult(int ExitCode, byte[] Output, string Error)
{
    private const int NotStarted = -1;
    private const int Unanswered = -2;

    public static GitResult CouldNotStart(string why) => new(NotStarted, [], $"git could not start: {why}");

    public static GitResult NoFolder(string folder) => new(128, [], $"there is no folder {folder}");

    public static GitResult NoAnswer(TimeSpan limit) => new(Unanswered, [], $"no answer within {limit.TotalSeconds:0} s");

    public bool Started => ExitCode != NotStarted;

    public bool TimedOut => ExitCode == Unanswered;

    public string Unchecked => $"{Error}; the tree was not checked";

    public bool Ok => ExitCode == 0;

    public string Text => Encoding.UTF8.GetString(Output);

    public string ErrorLine => string.Join(' ', Error.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    public string[] Entries => Text.Split('\0', StringSplitOptions.RemoveEmptyEntries);
}
