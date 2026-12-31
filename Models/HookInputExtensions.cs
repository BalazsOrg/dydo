namespace DynaDocs.Models;

public static class HookInputExtensions
{
    private static readonly Dictionary<string, string> ActionMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["write"] = "write",
        ["edit"] = "edit",
        ["notebookedit"] = "edit",
        ["bash"] = "execute",
        ["powershell"] = "execute",
        ["read"] = "read",
        ["glob"] = "read",
        ["grep"] = "read",
    };

    private static readonly HashSet<string> PathWriteTools = new(StringComparer.OrdinalIgnoreCase) { "write", "edit", "multiedit", "notebookedit" };
    private static readonly (string Header, WriteTargetKind Kind)[] PatchTargetHeaders =
    [
        ("*** Add File: ", WriteTargetKind.Add),
        ("*** Update File: ", WriteTargetKind.Update),
        ("*** Delete File: ", WriteTargetKind.Delete),
        ("*** Move to: ", WriteTargetKind.MoveTo),
    ];

    public static string GetAction(this HookInput input)
    {
        if (input.ToolName != null && ActionMap.TryGetValue(input.ToolName, out var action))
            return action;
        return "unknown";
    }

    public static string? GetFilePath(this HookInput input)
    {
        return input.ToolInput?.FilePath ?? input.ToolInput?.NotebookPath;
    }

    public static string? GetSearchPath(this HookInput input)
    {
        return input.ToolInput?.Path;
    }

    public static IReadOnlyList<WriteTarget> GetWriteTargets(this HookInput input)
    {
        if (string.Equals(input.ToolName, "apply_patch", StringComparison.OrdinalIgnoreCase))
            return ParsePatchTargets(input.ToolInput?.Command);

        var path = input.GetFilePath();
        return path != null && input.ToolName != null && PathWriteTools.Contains(input.ToolName)
            ? [new WriteTarget(path, WriteTargetKind.ToolPath)]
            : [];
    }

    private enum PatchSection { None, AddFile, UpdateFile }

    private static List<WriteTarget> ParsePatchTargets(string? patch)
    {
        var targets = new List<WriteTarget>();
        var section = PatchSection.None;
        foreach (var line in (patch ?? "").Split('\n'))
        {
            if (IsHunkBody(line, section))
                continue;

            var trimmed = line.Trim();
            foreach (var (header, kind) in PatchTargetHeaders)
            {
                if (!trimmed.StartsWith(header, StringComparison.Ordinal))
                    continue;
                targets.Add(new WriteTarget(trimmed[header.Length..].Trim(), kind));
                section = SectionAfter(kind);
            }
        }
        return targets;
    }

    private static bool IsHunkBody(string line, PatchSection section) => section switch
    {
        PatchSection.AddFile => line.StartsWith('+'),
        PatchSection.UpdateFile => line.Length > 0 && line[0] is ' ' or '+' or '-',
        _ => false,
    };

    private static PatchSection SectionAfter(WriteTargetKind kind) => kind switch
    {
        WriteTargetKind.Add => PatchSection.AddFile,
        WriteTargetKind.Update or WriteTargetKind.MoveTo => PatchSection.UpdateFile,
        _ => PatchSection.None,
    };

    public static string? GetCommand(this HookInput input)
    {
        return input.ToolInput?.Command;
    }
}
