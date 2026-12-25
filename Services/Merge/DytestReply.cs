namespace DynaDocs.Services.Merge;

/// <summary>What one <c>dytest</c> run answered: its exit code, and its stdout and stderr.</summary>
internal sealed record DytestReply(int ExitCode, string Output, string Error)
{
    /// <summary>The exit code of a run that never answered; <see cref="Error"/> says why.</summary>
    public const int NoAnswer = -1;
}
