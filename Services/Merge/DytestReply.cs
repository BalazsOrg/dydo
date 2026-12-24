namespace DynaDocs.Services.Merge;

/// <summary>What one <c>dytest</c> run answered: its exit code, and its stdout and stderr.</summary>
internal sealed record DytestReply(int ExitCode, string Output, string Error);
