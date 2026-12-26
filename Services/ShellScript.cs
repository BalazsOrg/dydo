namespace DynaDocs.Services;

/// <summary>A command string a shell or eval is given, and the dialect that shell reads it in.</summary>
internal sealed record ShellScript(string Text, ShellDialect Dialect, bool Encoded = false)
{
    public (ShellReader.Command Command, int Word, int Offset, ShellReader.Position Source)? Origin { get; init; }
}
