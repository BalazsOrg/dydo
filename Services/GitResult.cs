namespace DynaDocs.Services;

using System.Text;

/// <summary>One finished git call. <see cref="Output"/> keeps the raw bytes, so a binary patch survives.</summary>
internal sealed record GitResult(int ExitCode, byte[] Output, string Error)
{
    private const int NotStarted = -1;

    /// <summary>The answer of a git that never ran, which says nothing about the repository.</summary>
    public static GitResult CouldNotStart(string why) => new(NotStarted, [], $"git could not start: {why}");

    public bool Started => ExitCode != NotStarted;

    public bool Ok => ExitCode == 0;

    public string Text => Encoding.UTF8.GetString(Output);

    public string[] Entries => Text.Split('\0', StringSplitOptions.RemoveEmptyEntries);
}
