namespace DynaDocs.Services;

using System.Text;

/// <summary>One finished git call. <see cref="Output"/> keeps the raw bytes, so a binary patch survives.</summary>
internal sealed record GitResult(int ExitCode, byte[] Output, string Error)
{
    private const int NotStarted = -1;
    private const int Unanswered = -2;

    /// <summary>The answer of a git that never ran, which says nothing about the repository.</summary>
    public static GitResult CouldNotStart(string why) => new(NotStarted, [], $"git could not start: {why}");

    /// <summary>The answer for a folder that is not there. It holds no repository, whether git is installed or not.</summary>
    public static GitResult NoFolder(string folder) => new(128, [], $"there is no folder {folder}");

    /// <summary>The answer of a git that was stopped at its limit.</summary>
    public static GitResult NoAnswer(TimeSpan limit) => new(Unanswered, [], $"no answer within {limit.TotalSeconds:0} s");

    public bool Started => ExitCode != NotStarted;

    public bool TimedOut => ExitCode == Unanswered;

    /// <summary>What a check of a tree says when git did not start.</summary>
    public string Unchecked => $"{Error}; the tree was not checked";

    public bool Ok => ExitCode == 0;

    public string Text => Encoding.UTF8.GetString(Output);

    /// <summary>What git said went wrong, in one line.</summary>
    public string ErrorLine => string.Join(' ', Error.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    public string[] Entries => Text.Split('\0', StringSplitOptions.RemoveEmptyEntries);
}
