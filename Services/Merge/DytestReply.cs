namespace DynaDocs.Services.Merge;

internal sealed record DytestReply(int ExitCode, string Output, string Error)
{
    public const int NoAnswer = -1;
}
