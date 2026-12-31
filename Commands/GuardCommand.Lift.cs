namespace DynaDocs.Commands;

using System.Text.RegularExpressions;
using DynaDocs.Services;
using DynaDocs.Utils;

public static partial class GuardCommand
{
    private static readonly HashSet<string> GuardValueOptions =
        new(StringComparer.OrdinalIgnoreCase) { "--action", "--path", "--command", "--host" };

    private static readonly HashSet<string> GitGlobalValueOptions =
        new(StringComparer.Ordinal) { "-C", "-c", "--git-dir", "--work-tree", "--namespace", "--config-env" };

    private static readonly HashSet<string> GitFolderOptions =
        new(StringComparer.Ordinal) { "-C", "--git-dir", "--work-tree" };

    private const string GitIncludePath = "include.path=";

    private static int? BlockIfGuardLift(string command, DydoInvocationScanner.Scan scan)
    {
        if (!RunsDydo(command, scan, IsGuardLiftInvocation, LooseGuardLiftRegex()))
            return null;

        Console.Error.WriteLine("BLOCKED: dydo guard lift is user-only. Agents cannot run it.");
        Console.Error.WriteLine("  Only the user can lift the guard, from their own terminal.");
        Console.Error.WriteLine("  Ask the user to run it if a protected file must change.");
        return ExitCodes.ToolError;
    }

    private static bool IsGuardLiftInvocation(IReadOnlyList<string> words)
    {
        if (words.Count < 2 || !string.Equals(words[0], "guard", StringComparison.OrdinalIgnoreCase))
            return false;

        var at = 1;
        while (at < words.Count && words[at].StartsWith('-'))
            at += GuardValueOptions.Contains(words[at]) ? 2 : 1;
        return at < words.Count && string.Equals(words[at], "lift", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsLifted(string path, string directory, IOffLimitsService tiers) =>
        GuardLift.For(Environment.CurrentDirectory, new ConfigService(), named => tiers.IsPathOffLimits(named) != null)
            .IsLifted(LiftTarget(path, directory), DateTimeOffset.UtcNow);

    private static string? LiftRecordPattern(string path, string directory) =>
        GuardLift.IsRecord(LiftTarget(path, directory)) ? GuardLift.RecordPattern : null;

    private static string LiftTarget(string path, string directory) =>
        PathUtils.CollapseRelativeSegments(path.StartsWith('~') ? path : Path.Combine(directory, path));

    private static int? BlockIfLiftRecordContainer(FileOperation op, string directory)
    {
        var putsInto = op.Type is FileOperationType.Write or FileOperationType.Move
            || (op.Type == FileOperationType.Copy && !op.IsCopySource);
        if (!putsInto || !GuardLift.IsRecordContainer(LiftTarget(op.Path, directory)))
            return null;

        Console.Error.WriteLine("BLOCKED: Command changes the folder that holds the guard lift record.");
        Console.Error.WriteLine($"  Path: {op.Path}");
        Console.Error.WriteLine($"  Detected: {op.Type} via {op.Command}");
        return ExitCodes.ToolError;
    }

    private static int? BlockIfGitNamesLiftRecord(DydoInvocationScanner.Scan scan, string directory)
    {
        var named = scan.Commands.SelectMany(words => GitPathValues(words, directory)).FirstOrDefault(GuardLift.IsRecord);
        if (named == null)
            return null;

        Console.Error.WriteLine("BLOCKED: Command names the guard lift record, which is off-limits to all agents.");
        Console.Error.WriteLine($"  Path: {named}");
        Console.Error.WriteLine("  Only the user opens the guard, with dydo guard lift in their own terminal.");
        return ExitCodes.ToolError;
    }

    private static List<string> GitPathValues(IReadOnlyList<string> words, string directory)
    {
        var paths = new List<string>();
        var at = CommandPosition.Skip(words);
        if (at >= words.Count || CommandPosition.ProgramName(words[at]) != "git")
            return paths;

        for (var i = ReadGitGlobalOptions(words, at + 1, ref directory, paths) + 1; i < words.Count && words[i] != "--"; i++)
        {
            if (GitFileValue(words, ref i) is { } file)
                paths.Add(LiftTarget(file, directory));
        }

        return paths;
    }

    private static int ReadGitGlobalOptions(IReadOnlyList<string> words, int at, ref string directory, List<string> paths)
    {
        for (; at < words.Count && words[at].StartsWith('-'); at++)
        {
            var equals = words[at].IndexOf('=');
            var name = equals > 0 ? words[at][..equals] : words[at];
            var value = equals > 0 ? words[at][(equals + 1)..] : null;
            if (value == null && GitGlobalValueOptions.Contains(name) && at + 1 < words.Count)
                value = words[++at];
            var path = name switch
            {
                "-c" => IncludePath(value),
                _ when GitFolderOptions.Contains(name) => value,
                _ => null,
            };
            if (path == null)
                continue;

            paths.Add(LiftTarget(path, directory));
            if (name == "-C")
                directory = paths[^1];
        }

        return at;
    }

    private static string? GitFileValue(IReadOnlyList<string> words, ref int i)
    {
        var word = words[i];
        if (word is "-f" or "--file")
            return ++i < words.Count ? words[i] : null;
        if (word.StartsWith("--file=", StringComparison.Ordinal))
            return word["--file=".Length..];
        return word.StartsWith("-f", StringComparison.Ordinal) ? word[2..] : null;
    }

    private static string? IncludePath(string? setting) =>
        setting != null && setting.StartsWith(GitIncludePath, StringComparison.OrdinalIgnoreCase) ? setting[GitIncludePath.Length..] : null;

    [GeneratedRegex(@"\bdydo\b[\s\S]*?\bguard\b[\s\S]*?\blift\b", RegexOptions.IgnoreCase)]
    private static partial Regex LooseGuardLiftRegex();
}
