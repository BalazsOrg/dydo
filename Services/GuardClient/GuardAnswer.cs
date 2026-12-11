namespace DynaDocs.Services.GuardClient;

/// <summary>The guard's answer to one call, as a fresh <c>dydo guard</c> process gives it: its exit code, stdout and stderr.</summary>
public sealed record GuardAnswer(int ExitCode, string Stdout, string Stderr);
