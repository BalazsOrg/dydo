namespace DynaDocs.Services.Merge;

using DynaDocs.Utils;

internal sealed class MergeStop(int exitCode, IReadOnlyList<string> lines) : Exception(lines[0])
{
    public int ExitCode => exitCode;

    public IReadOnlyList<string> Lines => lines;

    public MergeStop And(string more) => new(ExitCode, [$"{Lines[0]}; {more}", .. Lines.Skip(1)]);

    public static MergeStop Refused(string reason, IEnumerable<string>? details = null) =>
        new(ExitCodes.ValidationErrors, [$"refused: {reason}", .. details ?? []]);

    public static MergeStop ToolError(string reason) => new(ExitCodes.ToolError, [$"error: {reason}"]);
}
