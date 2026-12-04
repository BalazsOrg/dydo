namespace DynaDocs.Services;

/// <summary>The shell that runs a command line. Unknown reads it both ways, failing closed.</summary>
internal enum ShellDialect
{
    Unknown,
    Posix,
    PowerShell,
}
