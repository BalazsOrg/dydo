namespace DynaDocs.Commands;

using System.Text.RegularExpressions;
using DynaDocs.Services;
using DynaDocs.Utils;

/// <summary>
/// The guard's side of <c>dydo guard lift</c> (DR 075 §9). The lift is the user's: the guard refuses
/// it in any agent tool call, and agents may not reach its record. The tiers match every path as they
/// always have; only the lift reads a target where the call runs (Codex's workdir, git's -C), to ask
/// the right repository's lift and to know a lift record's folder, the dydo folder of any git dir.
/// Every route the guard reads a path through refuses that folder: file tools, every file operation
/// the shell analyzer reads, and git's path-valued options, which it does not.
/// </summary>
public static partial class GuardCommand
{
    // dydo guard's own options that take a value; the subcommand is the first word that is neither.
    private static readonly HashSet<string> GuardValueOptions =
        new(StringComparer.OrdinalIgnoreCase) { "--action", "--path", "--command", "--host" };

    // git's options before its subcommand that take a value; of these -C, --git-dir and --work-tree
    // name a folder git works in.
    private static readonly HashSet<string> GitGlobalValueOptions =
        new(StringComparer.Ordinal) { "-C", "-c", "--git-dir", "--work-tree", "--namespace", "--config-env" };

    private static readonly HashSet<string> GitFolderOptions =
        new(StringComparer.Ordinal) { "-C", "--git-dir", "--work-tree" };

    private const string GitIncludePath = "include.path=";

    /// <summary>
    /// Refuses a command that runs <c>dydo guard lift</c>, anywhere in a chain, pipe or subshell and
    /// through every invocation form <paramref name="scan"/> reads; the lift is never an agent's to run.
    /// </summary>
    private static int? BlockIfGuardLift(string command, DydoInvocationScanner.Scan scan)
    {
        if (!RunsDydo(command, scan, IsGuardLiftInvocation, LooseGuardLiftRegex()))
            return null;

        Console.Error.WriteLine("BLOCKED: dydo guard lift is user-only. Agents cannot run it.");
        Console.Error.WriteLine("  Only the user can lift the guard, from their own terminal.");
        Console.Error.WriteLine("  Ask the user to run it if a protected file must change.");
        return ExitCodes.ToolError;
    }

    // guard, then its options, then lift as the subcommand: an option's value (--path lift) is not one.
    private static bool IsGuardLiftInvocation(IReadOnlyList<string> words)
    {
        if (words.Count < 2 || !string.Equals(words[0], "guard", StringComparison.OrdinalIgnoreCase))
            return false;

        var at = 1;
        while (at < words.Count && words[at].StartsWith('-'))
            at += GuardValueOptions.Contains(words[at]) ? 2 : 1;
        return at < words.Count && string.Equals(words[at], "lift", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Whether a lift opens <paramref name="path"/>, a path the protected tier holds as written. The lift
    /// reads it from <paramref name="directory"/>, where the call runs; no off-limits path of the project
    /// asking (<paramref name="tiers"/>) opens.
    /// </summary>
    private static bool IsLifted(string path, string directory, IOffLimitsService tiers) =>
        GuardLift.For(Environment.CurrentDirectory, new ConfigService(), named => tiers.IsPathOffLimits(named) != null)
            .IsLifted(LiftTarget(path, directory), DateTimeOffset.UtcNow);

    // A lift record's folder is off-limits whatever files-off-limits.md says, read from the directory
    // the call runs in: no agent may read, write or forge a lift.
    private static string? LiftRecordPattern(string path, string directory) =>
        GuardLift.IsRecord(LiftTarget(path, directory)) ? GuardLift.RecordPattern : null;

    // A path as the lift reads it: from the directory the call runs in, '.' and '..' collapsed. A '~'
    // path stays as written; the guard expands no home for it.
    private static string LiftTarget(string path, string directory) =>
        PathUtils.CollapseRelativeSegments(path.StartsWith('~') ? path : Path.Combine(directory, PathUtils.FromGitBash(path)));

    /// <summary>
    /// A shell operation that can put a folder into the folder holding a lift record's folder, a git
    /// dir, and so create or replace the record's folder: a copy into it, a link in it, or a move,
    /// whose destination the shell analyzer does not tell from its source. Changing a git dir's mode,
    /// deleting it or copying from it forges no lift.
    /// </summary>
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

    /// <summary>
    /// Refuses a git command whose path-valued option reaches a lift record's folder: the file git reads
    /// or writes through -f, --file or a -c include.path, and the folder it works in through -C,
    /// --git-dir or --work-tree. The shell analyzer reads none of them as a file operation. A relative
    /// value is read from where git runs: <paramref name="directory"/>, moved by -C.
    /// </summary>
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

    // The paths one git command's path-valued options name, each read from where git runs.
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

    // git's options before its subcommand, whose index it returns. -C moves where git runs, and it,
    // --git-dir and --work-tree name a folder git works in; -c may name an include.path file.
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

    // The file a git subcommand's word names: -f <file>, -f<file>, --file <file> or --file=<file>. i
    // moves past a separate value. An include.path is a config value only after -c; a subcommand's
    // include.path= is text, such as a search pattern.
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
