namespace DynaDocs.Services;

internal sealed record ShellScript(string Text, ShellDialect Dialect, bool Encoded = false)
{
    public (ShellReader.Command Command, int Word, int Offset, ShellReader.Position Source)? Origin { get; init; }
}
